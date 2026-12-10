# Font Finder

Font Finder is a fast native Windows app for browsing installed fonts. Preview a phrase or an alphabet sample in each font, star favorites, and add searchable categories. Suggested categories are based on recognizable font names and known typefaces; they are not AI or visual classifications. Sort fonts by name or by the font file’s modified date, and click the active sort button to reverse its direction. File dates are an approximation and may not match the installation date; when the modified date is unavailable, the creation date is used.

Download the latest Windows installer from the [releases page](https://github.com/kaychoro/font-finder/releases). The installer is currently unsigned, so Windows may display a warning. It runs on 64-bit Windows and includes the .NET runtime. Newer versions upgrade earlier installs.

Favorites, categories, preview text, preview size, and sort order are stored locally in `%LOCALAPPDATA%\FontFinder\settings.json`. Use Refresh, F5, or Ctrl+R after installing or removing fonts. Right-click a font to hide it; check Hidden to show and unhide it again. At startup, Font Finder checks GitHub for the latest release; you can skip a release or be reminded the next time you start the app.

## Symbol Finder

Search descriptions, character codes, and font names, or browse an installed font from the supported list. The index covers Webdings, Wingdings, Wingdings 2, Wingdings 3, and supported symbols in Segoe UI Symbol; it does not yet index other fonts. Symbol-font descriptions and Unicode equivalents are based on [Unicode's Wingdings and Webdings proposal](https://www.unicode.org/L2/L2012/12368-n4384.pdf), section 7. Some positions without published mappings are not listed.

**Copy character** copies the font-specific character; after pasting, select the font shown in the result. **Copy Unicode** copies the mapped standard character, which can look different or require a supporting font.

## Build and run

On Windows with the .NET 8 SDK (or newer SDK with .NET 8 support):

```powershell
dotnet run --project "font displayer.csproj"
```

To build a self-contained 64-bit executable:

```powershell
dotnet publish "font displayer.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o installer/publish
```

To build the MSI, install WiX 4.0.6 and its UI extension, then compile from the installer directory:

```powershell
dotnet tool install wix --version 4.0.6 --tool-path .tools
Push-Location installer
../.tools/wix.exe extension add WixToolset.UI.wixext/4.0.6
../.tools/wix.exe build FontFinder.wxs -ext WixToolset.UI.wixext -arch x64 -o FontFinder-Setup.msi
Pop-Location
```

The app icon is in `Assets`; the symbol indexes are embedded from the two TSV files. To regenerate the legacy mapping data, download the Unicode proposal linked above as `mapping-source.pdf` and run `generate-symbol-mappings.py` with Python and `pypdf` installed.
