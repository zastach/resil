#!/usr/bin/env python3
"""Deploy only explicitly allowlisted plugins to the Shockbyte build server."""
import argparse
import base64
import datetime as dt
import errno
import hashlib
import hmac
import os
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
TARGET_SENTINELS = {"TalkingNpc.cs", "REItemStudio.cs"}
PLUGINS = TARGET_SENTINELS | {"RECinematicStudio.cs"}
REMOTE_PLUGINS = "oxide/plugins"
REMOTE_BACKUPS = "oxide/re-deploy-backups"
EXPECTED_SERVER_LABEL_HASH = "4089c3290b51d95bdb63fc70e01763ccc0f7c6d3892c503ffcba7ca6641ebb40"


def resolve(names):
    resolved = {}
    for name in names:
        if name not in PLUGINS or name in resolved:
            raise ValueError(f"Plugin is not allowlisted or was specified twice: {name}")
        data = (ROOT / "rust-plugin" / name).read_bytes()
        plugin_name = re.escape(name.removesuffix(".cs").encode())
        if not data or not re.search(rb'\[Info\("' + plugin_name + rb'"\s*,', data):
            raise ValueError(f"Plugin metadata does not match filename: {name}")
        resolved[name] = data
    return resolved


def checksum(data):
    return hashlib.sha256(data).hexdigest()


def get_bytes(sftp, path):
    with sftp.open(path, "rb") as remote:
        return remote.read()


def put_verified(sftp, path, data):
    with sftp.open(path, "wb") as remote:
        remote.write(data)
    if checksum(get_bytes(sftp, path)) != checksum(data):
        raise RuntimeError(f"Upload verification failed: {path}")


def make_dir(sftp, path):
    try:
        sftp.mkdir(path, 0o700)
    except OSError:
        sftp.stat(path)


def confirm_target(sftp):
    candidates = []
    for entry in sftp.listdir("/"):
        match = re.fullmatch(r"(\d+)\. (.+)", entry)
        label = match[2] if match else entry
        if not hmac.compare_digest(checksum(label.encode()), EXPECTED_SERVER_LABEL_HASH):
            continue
        if "/" in entry or "\x00" in entry:
            continue
        candidates.append("/" + entry)
        if match:
            candidates.append("/" + match[1])
    if not candidates:
        raise RuntimeError("The approved build server is not listed in the SFTP root.")
    if len(candidates) > 2:
        raise RuntimeError("The build server display name matched multiple folders.")
    for base in candidates:
        try:
            for name in sorted(TARGET_SENTINELS):
                sftp.stat(f"{base}/{REMOTE_PLUGINS}/{name}")
        except OSError:
            continue
        print("Matched the approved build server and both installed plugin files.")
        return f"{base}/{REMOTE_PLUGINS}", f"{base}/{REMOTE_BACKUPS}"
    raise RuntimeError("The build server matched, but neither displayed SFTP path exposed both installed plugins.")


def deploy(sftp, release, run_id, plugin_dir=REMOTE_PLUGINS, backup_root=REMOTE_BACKUPS):
    sftp.stat(plugin_dir)
    make_dir(sftp, backup_root)
    rollback_dir = f"{backup_root}/{run_id}"
    # No sharing or reuse of a backup directory across deployments.
    sftp.mkdir(rollback_dir, 0o700)
    staged = {}
    applied = []
    fallbacks = {}
    use_atomic = True
    originals = {}
    try:
        for name, data in release.items():
            destination = f"{plugin_dir}/{name}"
            try:
                original = get_bytes(sftp, destination)
            except OSError as err:
                if err.errno != errno.ENOENT:
                    raise
                original = None
            originals[name] = original
            if original == data:
                print(f"{name}: already matches this release.")
                continue
            if original is not None:
                put_verified(sftp, f"{rollback_dir}/{name}.bak", original)
            tmp = f"{plugin_dir}/.{name}.{run_id}.staged"
            staged[name] = tmp
            put_verified(sftp, tmp, data)
        # Validate the rename mechanism using disposable files before swapping any plugin.
        probe_a = f"{plugin_dir}/.{run_id}.probe-a"
        probe_b = f"{plugin_dir}/.{run_id}.probe-b"
        use_atomic = True
        if staged:
            try:
                put_verified(sftp, probe_a, b"a")
                put_verified(sftp, probe_b, b"b")
                try:
                    sftp.posix_rename(probe_a, probe_b)
                except OSError:
                    use_atomic = False
                    if get_bytes(sftp, probe_a) != b"a" or get_bytes(sftp, probe_b) != b"b":
                        raise RuntimeError("The rejected overwrite changed the rename probe")
                    sftp.remove(probe_b)
                    sftp.rename(probe_a, probe_b)
                    print("Using verified standard SFTP rename with rollback copies.")
                if get_bytes(sftp, probe_b) != b"a":
                    raise RuntimeError("Rename check failed")
            finally:
                for path in (probe_a, probe_b):
                    try:
                        sftp.remove(path)
                    except OSError:
                        pass
        for name, tmp in staged.items():
            destination = f"{plugin_dir}/{name}"
            if use_atomic:
                sftp.posix_rename(tmp, destination)
            elif originals[name] is None:
                # Standard SFTP rename must fail if a destination appeared concurrently.
                sftp.rename(tmp, destination)
            else:
                keep = f"{plugin_dir}/.{name}.{run_id}.previous"
                if get_bytes(sftp, destination) != originals[name]:
                    raise RuntimeError(f"The installed plugin changed during deployment: {name}")
                sftp.rename(destination, keep)
                try:
                    sftp.rename(tmp, destination)
                except Exception:
                    try:
                        sftp.rename(keep, destination)
                    except Exception:
                        print(f"Manual recovery may be needed for {name}. Backups: {rollback_dir}",
                              file=sys.stderr)
                    raise
                fallbacks[name] = keep
            applied.append(name)
            if checksum(get_bytes(sftp, destination)) != checksum(release[name]):
                raise RuntimeError(f"Final checksum verification failed: {name}")
            print(f"{name}: uploaded and verified.")
    except BaseException:
        incomplete = []
        for name in reversed(applied):
            try:
                destination = f"{plugin_dir}/{name}"
                if originals[name] is None:
                    sftp.remove(destination)
                elif not use_atomic and name in fallbacks:
                    failed_file = f"{plugin_dir}/.{name}.{run_id}.failed"
                    sftp.rename(destination, failed_file)
                    sftp.rename(fallbacks[name], destination)
                    if get_bytes(sftp, destination) != originals[name]:
                        raise RuntimeError("Rollback checksum mismatch")
                else:
                    recovery = f"{plugin_dir}/.{name}.{run_id}.rollback"
                    put_verified(sftp, recovery, originals[name])
                    sftp.posix_rename(recovery, destination)
                    if get_bytes(sftp, destination) != originals[name]:
                        raise RuntimeError("Rollback checksum mismatch")
                print(f"{name}: restored previous state.")
            except Exception:
                incomplete.append(name)
        if incomplete:
            print(f"Manual rollback required for {', '.join(incomplete)}. Backups: {rollback_dir}",
                  file=sys.stderr)
        raise
    finally:
        for path in staged.values():
            try:
                sftp.remove(path)
            except OSError:
                pass
    for prior in fallbacks.values():
        try:
            sftp.remove(prior)
        except OSError:
            print("A transient previous-version file could not be cleaned up.")
    if applied:
        print(f"Rollback files: {rollback_dir}")
    print("File transfer verified. Rust plugin compilation and load are not verified by SFTP.")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("plugins", nargs="+")
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    release = resolve(args.plugins)
    for name, data in release.items():
        print(f"{name}: sha256 {checksum(data)}")
    if not args.apply:
        print("Dry run only; no credential accessed and no server contacted.")
        return

    import paramiko
    host = os.environ["SHOCKBYTE_SFTP_HOST"]
    port = int(os.environ.get("SHOCKBYTE_SFTP_PORT") or "22")
    stamp = dt.datetime.now(dt.timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
    expected = os.environ["SHOCKBYTE_SFTP_HOST_FINGERPRINT"].strip()
    if not re.fullmatch(r"SHA256:[A-Za-z0-9+/]{43}", expected):
        raise ValueError("Supply the trusted OpenSSH SHA256 fingerprint, without the algorithm prefix.")

    class VerifyPinnedHost(paramiko.MissingHostKeyPolicy):
        def missing_host_key(self, client, hostname, key):
            actual = "SHA256:" + base64.b64encode(hashlib.sha256(key.asbytes()).digest()).decode("ascii").rstrip("=")
            if not hmac.compare_digest(actual, expected):
                raise paramiko.SSHException("Shockbyte server host-key fingerprint does not match the trusted value.")

    with paramiko.SSHClient() as ssh:
        ssh.set_missing_host_key_policy(VerifyPinnedHost())
        ssh.connect(host, port=port, username=os.environ["SHOCKBYTE_SFTP_USER"],
                    password=os.environ["SHOCKBYTE_SFTP_PASSWORD"], allow_agent=False,
                    look_for_keys=False, timeout=15, auth_timeout=15, banner_timeout=15)
        with ssh.open_sftp() as sftp:
            deploy(sftp, release, stamp, *confirm_target(sftp))


if __name__ == "__main__":
    main()
