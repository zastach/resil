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
            root=plugins.removesuffix('/oxide/plugins')
            for d in ['RustDedicated_Data/Managed','oxide','oxide/extensions','oxide/.oxide','oxide/plugins','oxide/plugins/compiled','oxide/data/RustEdit','oxide/config','oxide/cache','oxide/compiled','oxide/libs','oxide/temp','carbon/extensions']:
                try: files=sftp.listdir(root+'/'+d)
                except OSError: continue
                print('REF Directory',d)
                for f in files:
                    if 'rustedit' in f.lower() or 'deployablecore' in f.lower():
                        print('REF File',d,f)
                        if f.lower().endswith('.dll'):
                            print('REF SHA',hashlib.sha256(helpers['get_bytes'](sftp,root+'/'+d+'/'+f)).hexdigest())
                        if f=='RustEdit.json':
                            import json
                            print('REF Auto',json.loads(helpers['get_bytes'](sftp,root+'/'+d+'/'+f).decode('utf-8-sig')).get('Automatic Updates'))
main()
