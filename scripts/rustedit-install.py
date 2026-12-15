import runpy, os, pathlib, re, hmac, base64, hashlib, datetime as dt, sys
helpers = runpy.run_path('scripts/deploy-shockbyte.py')
def main():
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
            plugins, backups = helpers["confirm_target"](sftp)
            managed = plugins.removesuffix('/oxide/plugins') + '/RustDedicated_Data/Managed'
            name = 'Oxide.Ext.RustEdit.dll'
            original = helpers['get_bytes'](sftp, managed + '/' + name)
            folder=backups+'/rustedit-2637-49644333391'
            current=hashlib.sha256(original).hexdigest()
            old='feb49a4395733b44e5b8edc7d4b95ffb9d5f11a5f5f5665fde1f2083c8c84cb7'
            new='5d785a066bfbe8b3a61d32e3300bda3d7dff49c093798b085fe6aaec0dfac2d2'
            if current!=old: raise RuntimeError('Installed file changed')
            if hashlib.sha256(helpers['get_bytes'](sftp,managed+'/Assembly-CSharp.dll')).digest()!=helpers['get_bytes'](sftp,folder+'/game.sha'):
                raise RuntimeError('Game build changed')
            data=helpers['get_bytes'](sftp,folder+'/patched.stage')
            if hashlib.sha256(data).hexdigest()!=new: raise RuntimeError('Checksum mismatch')
            helpers['deploy'](sftp,{name:data},'rustedit-'+stamp,managed,backups)
            print('VERIFIED installed', hashlib.sha256(data).hexdigest())
main()
