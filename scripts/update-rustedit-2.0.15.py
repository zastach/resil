#!/usr/bin/env python3
"""One-time, verified RustEdit extension update on the approved private build server."""
import base64
import datetime as dt
import hashlib
import hmac
import os
import pathlib
import re
import runpy
import urllib.request

NAME = "Oxide.Ext.RustEdit.dll"
SOURCE = "https://raw.githubusercontent.com/k1lly0u/Oxide.Ext.RustEdit/3b57c3a4bae8778a858f151bf00813c90d36decc/" + NAME
EXPECTED_BLOB = "f6e96e34fd488c3ade3581531ac5757e4de07a5c"
EXPECTED_SIZE = 516096
helpers = runpy.run_path(str(pathlib.Path(__file__).with_name("deploy-shockbyte.py")))

def release_bytes():
    with urllib.request.urlopen(SOURCE, timeout=45) as response:
        data = response.read(EXPECTED_SIZE + 1)
    blob = hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest()
    if len(data) != EXPECTED_SIZE or data[:2] != b"MZ" or blob != EXPECTED_BLOB:
        raise RuntimeError("Official RustEdit release verification failed")
    print("Verified RustEdit 2.0.15 against the pinned upstream Git blob")
    return data

def main():
    import paramiko
    data = release_bytes()
    expected = os.environ["SHOCKBYTE_SFTP_HOST_FINGERPRINT"].strip()
    if not re.fullmatch(r"SHA256:[A-Za-z0-9+/]{43}", expected):
        raise ValueError("Invalid pinned host fingerprint")
    class VerifyPinnedHost(paramiko.MissingHostKeyPolicy):
        def missing_host_key(self, client, hostname, key):
            actual = "SHA256:" + base64.b64encode(hashlib.sha256(key.asbytes()).digest()).decode().rstrip("=")
            if not hmac.compare_digest(actual, expected):
                raise paramiko.SSHException("Shockbyte host-key fingerprint mismatch")
    with paramiko.SSHClient() as ssh:
        ssh.set_missing_host_key_policy(VerifyPinnedHost())
        ssh.connect(os.environ["SHOCKBYTE_SFTP_HOST"], port=int(os.environ["SHOCKBYTE_SFTP_PORT"]),
                    username=os.environ["SHOCKBYTE_SFTP_USER"], password=os.environ["SHOCKBYTE_SFTP_PASSWORD"],
                    allow_agent=False, look_for_keys=False, timeout=15, auth_timeout=15, banner_timeout=15)
        with ssh.open_sftp() as sftp:
            plugins, backups = helpers["confirm_target"](sftp)
            if not plugins.endswith("/oxide/plugins"):
                raise RuntimeError("Unexpected target directory")
            root = plugins.removesuffix("/oxide/plugins")
            managed = root + "/RustDedicated_Data/Managed"
            old = helpers["get_bytes"](sftp, managed + "/" + NAME)
            if old[:2] != b"MZ":
                raise RuntimeError("Existing extension is not a PE DLL")
            print("Existing DLL SHA256:", hashlib.sha256(old).hexdigest())
            if old == data:
                print("RustEdit already matches 2.0.15; no replacement necessary.")
                return
            stamp = "rustedit-" + dt.datetime.now(dt.timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
            helpers["deploy"](sftp, {NAME: data}, stamp, managed, backups)
            print("RustEdit 2.0.15 DLL uploaded and verified; restart required.")

if __name__ == "__main__":
    main()
