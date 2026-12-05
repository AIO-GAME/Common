"""Check the name of a live file descriptor before and after a rename on Unix."""
import os
import sys
import tempfile
from pathlib import Path


def opened_path(stream):
    if sys.platform == "darwin":
        import fcntl
        # Darwin F_GETPATH writes a NUL-terminated path into a MAXPATHLEN buffer.
        data = fcntl.fcntl(stream.fileno(), 50, bytes(1024))
        return Path(os.fsdecode(data.split(b"\0", 1)[0]))
    if sys.platform.startswith("linux"):
        return Path(os.readlink(f"/proc/self/fd/{stream.fileno()}"))
    raise RuntimeError(f"No descriptor path probe for {sys.platform}")


with tempfile.TemporaryDirectory() as directory:
    root = Path(directory).resolve()
    old, moved = root / "item", root / "moved"
    old.write_bytes(b"old")
    with old.open("rb") as first:
        if opened_path(first) != old:
            raise RuntimeError("Opened file path differs from its registered name")
        old.rename(moved)
        old.write_bytes(b"new")
        with old.open("rb") as second:
            if (opened_path(first), opened_path(second)) != (moved, old):
                raise RuntimeError("Renamed and replacement handles did not resolve independently")
            if (first.read(), second.read()) != (b"old", b"new"):
                raise RuntimeError("Read the wrong file after replacement")
