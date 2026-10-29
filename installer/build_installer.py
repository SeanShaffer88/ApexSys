"""Build a self-contained x64 MSI from the licensed portable payload using WiX 4.0.6."""
from pathlib import Path
import hashlib
import subprocess
import sys
import uuid
import xml.etree.ElementTree as ET

root=Path(__file__).resolve().parents[1]
version=ET.parse(root/'src/HardwareLens/HardwareLens.csproj').findtext('.//Version')
payload=root/'artifacts'/('portable-'+version)
output=Path(sys.argv[1]).resolve()
wix=Path(sys.argv[2]).resolve()
output.mkdir(parents=True,exist_ok=True)
scratch=root/'artifacts'/'installer'
scratch.mkdir(parents=True,exist_ok=True)
ns='http://wixtoolset.org/schemas/v4/wxs'
ui='http://wixtoolset.org/schemas/v4/wxs/ui'
ET.register_namespace('',ns);ET.register_namespace('ui',ui)
def add(parent,name,**attrs):return ET.SubElement(parent,'{'+ns+'}'+name,attrs)
def ident(prefix,text):return prefix+hashlib.sha256(text.encode()).hexdigest()[:24]
document=ET.Element('{'+ns+'}Wix')
package=add(document,'Package',Name='Hardware Lens',Manufacturer='Sean Shaffer',Version=version,UpgradeCode='9869460E-E33F-4FCA-A1D1-504E1CF1C285',Scope='perMachine',InstallerVersion='500',Compressed='yes')
add(package,'MajorUpgrade',DowngradeErrorMessage='A newer version of Hardware Lens is already installed.')
add(package,'MediaTemplate',EmbedCab='yes',CompressionLevel='high')
add(package,'Icon',Id='HardwareLensIcon',SourceFile=str(root/'src/HardwareLens/Assets/HardwareLens.ico'))
add(package,'Property',Id='ARPPRODUCTICON',Value='HardwareLensIcon')
add(package,'Property',Id='ARPCONTACT',Value='Sean Shaffer')
add(package,'Property',Id='ARPURLINFOABOUT',Value='https://github.com/SeanShaffer88/hardware-lens')
programFiles=add(package,'StandardDirectory',Id='ProgramFiles64Folder')
install=add(programFiles,'Directory',Id='INSTALLFOLDER',Name='Hardware Lens')
menu=add(package,'StandardDirectory',Id='ProgramMenuFolder')
menuFolder=add(menu,'Directory',Id='ApplicationProgramsFolder',Name='Hardware Lens')
feature=add(package,'Feature',Id='Complete',Title='Hardware Lens',Level='1')
directories={Path('.'):install}
def ensure_dir(relative):
    if relative in directories:return directories[relative]
    parent=ensure_dir(relative.parent)
    result=add(parent,'Directory',Id=ident('D_',relative.as_posix()),Name=relative.name)
    directories[relative]=result
    return result
files=sorted(f for f in payload.rglob('*') if f.is_file() and f.suffix!='.pdb' and f.name!='portable.flag' and f.relative_to(payload).parts[0]!='Data')
if not files or not (payload/'HardwareLens.exe').is_file():raise RuntimeError('Publish the app and run package.py first.')
for file in files:
    relative=file.relative_to(payload)
    parent=ensure_dir(relative.parent)
    componentId=ident('C_',relative.as_posix())
    component=add(parent,'Component',Id=componentId,Guid=str(uuid.uuid5(uuid.NAMESPACE_URL,'hardware-lens/'+relative.as_posix())).upper())
    attrs={'Id':ident('F_',relative.as_posix()),'Source':str(file),'KeyPath':'yes','Name':file.name}
    if relative.as_posix()=='HardwareLens.exe':attrs['Id']='HardwareLensExe'
    add(component,'File',**attrs)
    add(feature,'ComponentRef',Id=componentId)
shortcut=add(menuFolder,'Component',Id='StartMenuShortcut',Guid='37E0A815-0F32-49E6-A82B-09AC6C7E7089')
add(shortcut,'Shortcut',Id='ApplicationStartMenuShortcut',Name='Hardware Lens',Description='Hardware Information And Benchmarks',Target='[INSTALLFOLDER]HardwareLens.exe',WorkingDirectory='INSTALLFOLDER',Icon='HardwareLensIcon',IconIndex='0')
add(shortcut,'RemoveFolder',Id='RemoveStartMenuFolder',On='uninstall')
add(shortcut,'RegistryValue',Root='HKLM',Key=r'Software\HardwareLens',Name='Installed',Type='integer',Value='1',KeyPath='yes')
add(feature,'ComponentRef',Id='StartMenuShortcut')
ET.SubElement(package,'{'+ui+'}WixUI',{'Id':'WixUI_InstallDir','InstallDirectory':'INSTALLFOLDER'})
licenseText=(root/'LICENSE').read_text(encoding='utf-8').replace('\\',r'\\').replace('{',r'\{').replace('}',r'\}').replace('\n',r'\par '+ '\n')
licenseFile=scratch/'License.rtf';licenseFile.write_text(r'{\rtf1\ansi\deff0{\fonttbl{\f0 Segoe UI;}}\fs20 '+licenseText+'}',encoding='ascii')
add(package,'WixVariable',Id='WixUILicenseRtf',Value=str(licenseFile))
source=scratch/'HardwareLens.wxs';ET.indent(document,space='  ');ET.ElementTree(document).write(source,encoding='utf-8',xml_declaration=True)
target=output/f'HardwareLens-{version}-setup-win-x64.msi'
subprocess.run([str(wix),'build',str(source),'-arch','x64','-ext','WixToolset.UI.wixext','-o',str(target),'-intermediateFolder',str(scratch/'obj')],cwd=root,check=True)
symbols=target.with_suffix('.wixpdb')
if symbols.exists():symbols.replace(scratch/symbols.name)
print(f'Built {target.name}: {target.stat().st_size:,} bytes, {len(files)} payload files')
