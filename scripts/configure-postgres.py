#!/usr/bin/env python3
"""Configure the local Aspire secret and recover a stopped PostgreSQL development volume."""

import json
import os
import secrets
import shutil
import subprocess
import sys
import time
from contextlib import contextmanager
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
APPHOST = ROOT / "src" / "Prodexa.AppHost" / "Prodexa.AppHost.csproj"
SECRET_KEY = "Parameters:postgres-password"
VOLUME = "prodexa-postgres-age"
IMAGE = "docker.io/apache/age:release_PG17_1.7.0"
DATA = "/var/lib/postgresql/data"


def run(*args, input_text=None, env=None, required=True):
    # Credentials and subprocess output must not be included in generic errors.
    executable = shutil.which(args[0])
    if executable is None:
        raise RuntimeError(f"Required executable '{args[0]}' was not found on PATH.")

    try:
        result = subprocess.run(
            (executable, *args[1:]),
            input=None if input_text is None else input_text.encode("utf-8"),
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            env=env,
            cwd=ROOT,
            check=False,
        )
    except OSError as error:
        raise RuntimeError(f"Could not start {args[0]} {args[1]} (OS error {error.winerror if hasattr(error, 'winerror') else error.errno}).") from error

    if required and result.returncode:
        raise RuntimeError(f"{args[0]} {args[1]} failed (exit {result.returncode}).")

    return result


def output(result):
    return result.stdout.decode("utf-8").rstrip("\r\n")


def get_password():
    result = run("dotnet", "user-secrets", "list", "--project", str(APPHOST))
    prefix = SECRET_KEY + " = "

    for line in output(result).splitlines():
        if line.startswith(prefix) and line[len(prefix):]:
            return line[len(prefix):]

    return secrets.token_hex(32)


def save_password(password):
    # Aspire 17 moved CLI-managed secrets to its own environment-specific store.
    # Keep the .NET store in sync for direct AppHost launches as well.
    env = dict(os.environ, PRODEXA_RECOVERY_PASSWORD=password)
    run(
        "dotnet", "tool", "run", "aspire", "secret", "set", SECRET_KEY,
        "--apphost", str(APPHOST), "--environment", "Development",
        "--envvar", "PRODEXA_RECOVERY_PASSWORD", "--non-interactive",
        env=env,
    )
    run(
        "dotnet", "user-secrets", "set", "--project", str(APPHOST),
        input_text=json.dumps({SECRET_KEY: password}),
    )


def ensure_stopped():
    containers = output(run("docker", "ps", "--filter", f"volume={VOLUME}", "--format", "{{.Names}}")).splitlines()

    if containers:
        raise RuntimeError("Stop Aspire and all containers using the Prodexa volume first: " + ", ".join(containers))


@contextmanager
def temporary_postgres(password, recovery):
    # Use a private network namespace and an OS-authenticated local socket.
    # The temporary HBA file lives in the container, never in the data volume.
    ensure_stopped()
    command = (
        'test -s "$PGDATA/PG_VERSION" || { echo "Missing initialized PGDATA" >&2; exit 1; }; '
        'exec postgres -D "$PGDATA" -c listen_addresses=127.0.0.1 '
        '-c unix_socket_directories=/tmp'
    )

    if recovery:
        command = (
            "umask 077; printf '%s\\n' 'local all postgres peer' "
            "'host all postgres 127.0.0.1/32 scram-sha-256' "
            "> /tmp/prodexa-recovery-hba.conf; " + command
            + " -c hba_file=/tmp/prodexa-recovery-hba.conf"
        )

    env = dict(os.environ, POSTGRES_PASSWORD=password)
    container = output(run(
        "docker", "run", "--detach", "--network", "none",
        "--user", "postgres", "--entrypoint", "sh",
        "--mount", f"type=volume,source={VOLUME},target={DATA}",
        "--env", f"PGDATA={DATA}", "--env", "POSTGRES_PASSWORD",
        IMAGE, "-ec", command, env=env,
    ))

    try:
        for _ in range(60):
            state = run("docker", "inspect", "--format", "{{.State.Status}}", container)
            if output(state) != "running":
                # Only startup diagnostics are emitted here, before any password change.
                logs = run("docker", "logs", "--tail", "12", container, required=False)
                details = (logs.stdout + logs.stderr).decode("utf-8", errors="replace").strip()
                raise RuntimeError("Temporary PostgreSQL exited during startup.\n" + details)

            ready = run(
                "docker", "exec", container, "pg_isready", "-h", "127.0.0.1",
                "-U", "postgres", "-d", "postgres", required=False,
            )

            if ready.returncode == 0:
                break

            time.sleep(1)
        else:
            raise RuntimeError("Temporary PostgreSQL did not become ready.")

        yield container
    finally:
        state = run("docker", "inspect", "--format", "{{.State.Running}}", container, required=False)
        if output(state) == "true":
            run("docker", "stop", "--time", "60", container)

        # Remove only the temporary container, not its named volume.
        run("docker", "rm", container)


def tcp_authenticates(container):
    result = run(
        "docker", "exec", container, "sh", "-ec",
        'PGPASSWORD="$POSTGRES_PASSWORD" exec psql -X -w -h 127.0.0.1 -U postgres -d postgres -Atc "SELECT 1"',
        required=False,
    )

    return result.returncode == 0 and output(result) == "1"


def synchronize(container, password):
    if tcp_authenticates(container):
        return

    # Peer authenticates the Linux postgres user, independently of the old role password.
    # psql encrypts the new password before sending ALTER ROLE to PostgreSQL.
    run(
        "docker", "exec", "-i", "--user", "postgres", container,
        "psql", "-X", "-w", "-h", "/tmp", "-U", "postgres", "-d", "postgres",
        "-v", "ON_ERROR_STOP=1", "-c", "SET password_encryption = 'scram-sha-256'",
        "-c", r"\password postgres", input_text=f"{password}\n{password}\n",
    )

    if not tcp_authenticates(container):
        raise RuntimeError("Password synchronization failed inside the recovery container.")


def configure():
    # Always use the repository-pinned CLI rather than a global Aspire executable.
    result = run("dotnet", "tool", "run", "aspire", "--version", required=False)
    if result.returncode != 0:
        raise RuntimeError("The repository Aspire CLI is not restored. Run 'dotnet tool restore' from the repository root.")

    ensure_stopped()
    if os.environ.get("Parameters__postgres-password") or os.environ.get(SECRET_KEY):
        raise RuntimeError("Remove the PostgreSQL parameter environment override before recovery.")
    volumes = output(run("docker", "volume", "ls", "--format", "{{.Name}}")).splitlines()
    password = get_password()

    if VOLUME not in volumes:
        save_password(password)
        print("Local AppHost PostgreSQL secret configured. Start Aspire normally.")
        return

    # Reuse the saved secret. Repair via peer only if ordinary authentication fails.
    with temporary_postgres(password, recovery=False) as container:
        already_configured = tcp_authenticates(container)

    # Persist the selected secret before changing the database. If the CLI cannot
    # save it, leave the existing role password untouched.
    save_password(password)

    if not already_configured:
        print("Existing PostgreSQL password differs from the AppHost secret; recovering.")
        with temporary_postgres(password, recovery=True) as container:
            synchronize(container, password)

        # Verify a fresh server with the original HBA, not the recovery configuration.
        with temporary_postgres(password, recovery=False) as container:
            if not tcp_authenticates(container):
                raise RuntimeError("TCP authentication failed with the original PostgreSQL configuration.")

    print("PostgreSQL authentication verified; Aspire Development and .NET secrets synchronized.")


if __name__ == "__main__":
    try:
        configure()
    except (OSError, RuntimeError) as error:
        print(f"PostgreSQL configuration failed: {error}", file=sys.stderr)
        sys.exit(1)
