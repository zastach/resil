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
            if hashlib.sha256(original).hexdigest() != 'feb49a4395733b44e5b8edc7d4b95ffb9d5f11a5f5f5665fde1f2083c8c84cb7':
                raise RuntimeError('Unexpected installed extension')
            if sys.argv[1:] == ['stage']:
                helpers['make_dir'](sftp,backups)
                folder=backups+'/rustedit-2637-'+os.environ['GITHUB_RUN_ID']
                sftp.mkdir(folder,0o700)
                helpers['put_verified'](sftp,folder+'/original.bak',original)
                data=pathlib.Path('patched.dll').read_bytes()
                helpers['put_verified'](sftp,folder+'/patched.stage',data)
                helpers['put_verified'](sftp,folder+'/game.sha',hashlib.sha256(pathlib.Path('game.dll').read_bytes()).digest())
                print('VERIFIED staged and backed up',hashlib.sha256(data).hexdigest())
                return
            pathlib.Path('original.dll').write_bytes(original)
            sftp.get(managed + '/Assembly-CSharp.dll', 'game.dll')
main()
