"""Run project scripts with Git Bash on Windows, preserving stdin and exit status."""
import os
from pathlib import Path
import shutil
import subprocess
import sys

bash = "bash"
if os.name == "nt" and (git := shutil.which("git")):
    candidate = Path(git).parent.parent / "bin/bash.exe"
    if candidate.is_file():
        bash = str(candidate)

if len(sys.argv) < 2:
    sys.exit("Usage: python .claude/run-bash.py <script> [arguments...]")
sys.exit(subprocess.call([bash, *sys.argv[1:]]))
