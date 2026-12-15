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
            import json
            cfg=json.loads(helpers['get_bytes'](sftp,root+'/oxide/config/RustEdit.json').decode('utf-8-sig'))
            print('REF config keys',list(cfg.keys()))
            for k,v in cfg.items():
                if 'update' in k.lower() and isinstance(v,(bool,dict)):print('REF update',k,str(v)[:150])
            for d in ['','/oxide/logs','/logs']:
                try: entries=sftp.listdir_attr(root+d)
                except OSError: continue
                logs=sorted([e for e in entries if e.filename.endswith(('.txt','.log')) and ('oxide' in e.filename.lower() or 'rustedit' in e.filename.lower() or 'latest' in e.filename.lower() or 'console' in e.filename.lower())],key=lambda e:e.st_mtime,reverse=True)
                for e in logs[:2]:
                    print('REF log',e.filename,e.st_size)
                    with sftp.open(root+d+'/'+e.filename,'rb') as h:
                        h.seek(max(0,e.st_size-2000000))
                        lines=h.read().decode(errors='ignore').splitlines()
                        for line in [l for l in lines if 'rustedit' in l.lower() and any(w in l.lower() for w in ['update','download','install','loaded extension','replac','restor']) and 'http' not in l.lower()][-6:]: print('REF',line[:180])
main()
