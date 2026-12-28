# Publishing to the Steam Workshop

Two ways; use one.

Either way an upload sets the files, the picture (`preview.png`), the description (`description.txt`) and the change note (`change-note.txt`,
whose first line names the version). **Edit those here, not on Steam:** the next upload overwrites the description there. The title and visibility
are only changed on the item's Steam page.

## From a Windows PC

The Steam login stays on that PC. `tools/package.sh`, then `tools/package-publisher.sh`, make `dist/BuildableRoads-<version>-publisher.zip`:
extract it and run `Publish.cmd`. The first run makes a private item, later ones (also from a newer zip) update it. It keeps SteamCMD and the
item's number in `%LOCALAPPDATA%\BuildableRoadsWorkshop`: keep `item.txt` there, or the next run makes a second item.

## From GitHub, by itself

`.github/workflows/workshop.yml` tests, packs and uploads the mod whenever a commit on `main` has a version (in `meitou.json` and
`Directory.Build.props`) that is not published yet, or a changed `description.txt` or `preview.png`. Without the set-up below it does nothing.

### Set-up, once

The Steam account must own Kenshi. **`STEAM_CONFIG_VDF` is a saved Steam login: treat it like a password.** Never put it in a file of this
repository, a chat or an issue. An account of its own that owns Kenshi keeps your main one out of it.

1. On Windows, unpack [SteamCMD](https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip) to `C:\steamcmd` and sign in once, with your
   account name for `NAME`. It asks for the password and Steam Guard code itself.

   ```powershell
   C:\steamcmd\steamcmd.exe +login NAME +quit
   ```

2. Copy the saved login to the clipboard:

   ```powershell
   [Convert]::ToBase64String([IO.File]::ReadAllBytes('C:\steamcmd\config\config.vdf')) | Set-Clipboard
   ```

3. On GitHub: Settings, Secrets and variables, Actions, **Secrets**: add `STEAM_CONFIG_VDF` (paste) and `STEAM_USERNAME`.
4. Actions, **Steam Workshop**, Run workflow, tick **Create the Workshop item**. The run's summary gives the item's number.
5. Same settings page, **Variables**: add `WORKSHOP_ID` with that number.
6. Open the item's page. It is private: check it, accept Steam's Workshop agreement if asked, and make it public when you are ready.

If an upload later fails at the login, Steam has ended it: repeat steps 1 to 3. To take the access away, deauthorise all devices in Steam's
Steam Guard settings and delete the two secrets.
