"""Smoke-test the real pinned CLI and secret writer without a Docker dependency."""

import runpy
import secrets
from pathlib import Path


def main():
    script = Path(__file__).with_name("configure-postgres.py")
    recovery = runpy.run_path(str(script))
    version = recovery["output"](recovery["run"]("dotnet", "tool", "run", "aspire", "--version"))

    if "17.0.0" not in version:
        raise RuntimeError("The repository did not resolve Aspire CLI 17.0.0.")

    # This test runs on an isolated CI runner, never against a development database.
    password = secrets.token_hex(32)
    recovery["save_password"](password)

    if recovery["get_password"]() != password:
        raise RuntimeError("The local .NET secret could not be read back.")

    print("Pinned Aspire CLI and secret writer verified.")


if __name__ == "__main__":
    main()
