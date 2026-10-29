# Windows Installer

Build the app and run `package.py` first so dependency licenses are included in the portable payload. The MSI installs the same self-contained x64 payload, includes a location picker, creates a Start Menu shortcut, supports major upgrades, and registers with Windows Installed Apps for removal.

The installer includes the .NET runtime. The separately installed official signed PawnIO driver remains a prerequisite for privileged CPU sensors; packaging does not silently install or modify drivers. Existing user reports and benchmark history in Local AppData are not owned or removed by the MSI.

```powershell
dotnet tool install wix --version 4.0.6 --tool-path ../tools/wix4
../tools/wix4/wix.exe extension add WixToolset.UI.wixext/4.0.6
python installer/build_installer.py artifacts/release ../tools/wix4/wix.exe
```

The output is one `ApexSys-<version>-setup-win-x64.msi`. Publish it alongside one `ApexSys-<version>-portable-win-x64.zip`. Keep checksum values in release notes rather than as a third download. GitHub's automatically generated source archives are managed by GitHub.

When the WiX UI extension is already installed outside the current checkout, set `WIX_UI_EXTENSION` to its existing `WixToolset.UI.wixext.dll`. The builder also checks the checkout and shared Git checkout `.wix/extensions/WixToolset.UI.wixext/4.0.6/wixext4/` directories. It fails with a precise message instead of silently downloading a package.
