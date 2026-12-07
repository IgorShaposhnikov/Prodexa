#!/usr/bin/env python3
"""Configure the local Aspire PostgreSQL secret and repair an existing development volume."""

import json
import os
import secrets
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
APPHOST = ROOT / "src" / "Prodexa.AppHost" / "Prodexa.AppHost.csproj"
VOLUME = "prodexa-postgres-age"
IMAGE = "docker.io/apache/age:release_PG17_1.7.0"


def run(*args, input_text=None, env=None, required=True):
    # Never echo subprocess commands, output or arguments containing credentials.
    result = subprocess.run(
        args,
        input=None if input_text is None else input_text.encode("utf-8"),
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        env=env,
        cwd=ROOT,
        check=False,
    )

    if required and result.returncode:
        raise RuntimeError(f"{args[0]} {args[1]} failed (exit {result.returncode}).")

    return result


def output(result):
    return result.stdout.decode("utf-8").rstrip("\r\n")


def save_password(password):
    # JSON on stdin keeps the password out of the command line and terminal output.
    run(
        "dotnet", "user-secrets", "set", "--project", str(APPHOST),
        input_text=json.dumps({"Parameters:postgres-password": password}),
    )


def socket_ready(container):
    for _ in range(60):
        result = run(
            "docker", "exec", container, "psql", "-X", "-w", "-U", "postgres",
            "-d", "postgres", "-Atc", "SELECT 1", required=False,
        )

        if result.returncode == 0 and output(result) == "1":
            return

        time.sleep(1)

    raise RuntimeError("PostgreSQL is not accessible through its local socket. Check the container logs and local authentication.")


def tcp_authenticates(container):
    result = run(
        "docker", "exec", container, "sh", "-ec",
        'PGPASSWORD="$POSTGRES_PASSWORD" exec psql -X -w -h 127.0.0.1 -U postgres -d postgres -Atc "SELECT 1"',
        required=False,
    )

    return result.returncode == 0 and output(result) == "1"


def synchronize(container, password):
    socket_ready(container)

    if not tcp_authenticates(container):
        # psql encrypts the password client-side before issuing ALTER ROLE.
        # No password is passed as a process argument or written to an SQL file.
        run(
            "docker", "exec", "-i", container, "psql", "-X", "-w", "-U", "postgres",
            "-d", "postgres", "-v", "ON_ERROR_STOP=1", "-c", r"\password postgres",
            input_text=f"{password}\n{password}\n",
        )

    if not tcp_authenticates(container):
        raise RuntimeError("TCP authentication still fails; the database volume has not been deleted.")

    save_password(password)


def configure():
    containers = output(run("docker", "ps", "--filter", f"volume={VOLUME}", "--format", "{{.ID}}")).splitlines()
    volumes = output(run("docker", "volume", "ls", "--format", "{{.Name}}")).splitlines()

    if len(containers) > 1:
        raise RuntimeError("Multiple running containers use the Prodexa volume. Stop the duplicate AppHosts first.")

    if containers:
        container = containers[0]
        password = output(run("docker", "exec", container, "printenv", "POSTGRES_PASSWORD"))

        if not password:
            raise RuntimeError("The running container has no POSTGRES_PASSWORD.")

        synchronize(container, password)
        print("PostgreSQL authentication verified; AppHost secret saved. Restart Aspire.")
        return

    if VOLUME not in volumes:
        # No database has been initialized, so a new local secret is safe.
        save_password(secrets.token_hex(32))
        print("Local AppHost PostgreSQL secret configured. Start Aspire normally.")
        return

    # Recover an existing stopped volume in an isolated container, without exposing a port.
    password = secrets.token_hex(32)
    env = dict(os.environ, POSTGRES_PASSWORD=password)
    container = output(run(
        "docker", "run", "--detach", "--rm", "--network", "none",
        "--mount", f"type=volume,source={VOLUME},target=/var/lib/postgresql/data",
        "--env", "POSTGRES_PASSWORD", IMAGE, env=env,
    ))

    try:
        synchronize(container, password)
    finally:
        run("docker", "stop", container)

    print("Existing PostgreSQL volume recovered; AppHost secret saved. Start Aspire normally.")


if __name__ == "__main__":
    try:
        configure()
    except (OSError, RuntimeError) as error:
        print(f"PostgreSQL configuration failed: {error}", file=sys.stderr)
        sys.exit(1)
