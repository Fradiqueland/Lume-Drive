"""Create macOS ZIPs on Windows while preserving symlinks and Unix executable bits."""
from pathlib import Path
import hashlib,json,os,plistlib,posixpath,stat,struct,zipfile
BASE=Path(__file__).resolve().parent
VERSION='0.8.0-beta.1'
DESKTOP=Path.home()/'Desktop'
SOURCE=['main.cjs','preload.cjs','store.cjs','backup.cjs','bridge.cjs','worker.cjs','translations.tsv']
def digest(p):
    h=hashlib.sha256()
    with p.open('rb') as f:
        for b in iter(lambda:f.read(1024*1024),b''):h.update(b)
    return h.hexdigest()
def paths(root):
    for parent,dirs,files in os.walk(root,followlinks=False):
        for name in sorted(dirs+files):yield Path(parent)/name
def build(arch,label,cpu):
    root=BASE/'release'/('Lume Drive-darwin-'+arch)
    bundle=root/'Lume Drive.app';resources=bundle/'Contents/Resources';app=resources/'app'
    import shutil
    for name in SOURCE:shutil.copyfile(BASE/name,app/name)
    for name in ['ui','telegram']:shutil.copytree(BASE/name,app/name,dirs_exist_ok=True)
    shutil.copyfile(BASE/'README-MAC.txt',root/'README-MAC.txt')
    plist_path=bundle/'Contents/Info.plist'
    props=plistlib.loads(plist_path.read_bytes());assert props['LSMinimumSystemVersion']=='13.0'
    props['LSApplicationCategoryType']='public.app-category.productivity'
    if (BASE/'lume.icns').exists():
        shutil.copyfile(BASE/'lume.icns',resources/'lume.icns');props['CFBundleIconFile']='lume.icns'
    plist_path.write_bytes(plistlib.dumps(props))
    registration=json.loads((app/'app-registration.json').read_text(encoding='utf-8-sig'))
    assert set(registration)=={'ApiId','ApiHash'} and isinstance(registration['ApiId'],int) and len(registration['ApiHash'])==32
    # Detect accidental host-specific native dependencies before distribution.
    native=[bundle/'Contents/MacOS/Lume Drive',*app.glob('node_modules/**/*.node')]
    assert len(native)==2
    for p in native:
        with p.open('rb') as f:h=f.read(12)
        assert h[:4]==b'\xcf\xfa\xed\xfe' and struct.unpack('<I',h[4:8])[0]==cpu,(arch,p.name)
    forbidden={'accounts.encrypted','catalog.json','transfers.json','settings.json','application.dpapi'}
    for p in paths(app):assert p.name not in forbidden,p
    archive=DESKTOP/f'LumeDrive-Mac-{VERSION}-{label}.zip'
    assert not archive.exists(),'Preserve existing release: '+str(archive)
    symlinks=0;executable=0
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED,compresslevel=6,allowZip64=True) as z:
        for p in paths(root):
            rel=p.relative_to(root).as_posix();info=zipfile.ZipInfo(rel);info.create_system=3
            if p.is_symlink():
                target=os.readlink(p).replace('\\','/')
                resolved=posixpath.normpath(posixpath.join(posixpath.dirname(rel),target))
                assert not posixpath.isabs(target) and not resolved.startswith('../'),(rel,target)
                info.external_attr=(stat.S_IFLNK|0o777)<<16;z.writestr(info,target.encode());symlinks+=1
            elif p.is_dir():
                info.filename+='/';info.external_attr=((stat.S_IFDIR|0o755)<<16)|0x10;z.writestr(info,b'')
            else:
                with p.open('rb') as f:magic=f.read(4)
                is_exec=magic in [b'\xcf\xfa\xed\xfe',b'\xce\xfa\xed\xfe',b'\xca\xfe\xba\xbe']
                mode=0o755 if is_exec else 0o644;executable+=is_exec
                info.external_attr=(stat.S_IFREG|mode)<<16;info.compress_type=zipfile.ZIP_DEFLATED
                with z.open(info,'w',force_zip64=True) as out,p.open('rb') as inp:shutil.copyfileobj(inp,out,1024*1024)
    with zipfile.ZipFile(archive) as z:
        assert z.testzip() is None
        main=z.getinfo('Lume Drive.app/Contents/MacOS/Lume Drive');assert (main.external_attr>>16)&0o111
        assert symlinks>=10 and executable>=8,(symlinks,executable)
        assert len(z.read('Lume Drive.app/Contents/Resources/app/main.cjs'))==(BASE/'main.cjs').stat().st_size
    result={'architecture':arch,'zip':str(archive),'bytes':archive.stat().st_size,'sha256':digest(archive),'symlinks':symlinks,'executables':executable,'nativeMacTested':False,'signedByPublisher':False,'notarized':False,'minimumMacOS':'13.0','registration':'application fields only; no accounts'}
    print(json.dumps(result));return result
if __name__=='__main__':
    result=[build('arm64','Apple-Silicon',0x100000c),build('x64','Intel',0x1000007)]
    (BASE/'evidence/releases.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    (DESKTOP/f'LumeDrive-Mac-{VERSION}-SHA256.txt').write_text('\n'.join(x['sha256']+'  '+Path(x['zip']).name for x in result)+'\n',encoding='utf-8')
