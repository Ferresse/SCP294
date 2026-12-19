# SCP294

EXILED 9.15 plugin for SCP: Secret Laboratory 14.2: SCP-294, the anomalous drink machine.

## How players use it
1. Get a coin.
2. Hold the coin, walk up to the machine and press **E**. The drink is random (every drink is equally likely).
3. The machine takes the coin, pours for a few seconds and drops the cup in front of it. Pick it up and use it to drink.
   - Rolling `SCP-294` breaks the machine for the rest of the round.

## Admin (RA, permission `scp294.admin`)
`scp294 spawn | savespot | remove | reload | refill | list | give <drink>`
(in the client console type them with a slash: `/scp294 spawn`)

- `savespot` places a machine against the wall you look at and prints a `spawn_points` entry for the config.
- To tweak the model: edit `model` in the config, run `reload configs`, then `scp294 reload`.

## Config
`%APPDATA%\EXILED\Configs\Plugins\scp294\7777.yml`: spawn points, coin cost, uses/restock, the model (every box/text/light),
and the full drink list (names, message, heal/damage, effects, kill, special, backfire chance, random_weight).

## Requirements
- SCP: Secret Laboratory dedicated server **14.2.x**
- **EXILED 9.15+** (ExMod-Team)

## Installation
1. Download `SCP294.dll` from the [Releases](../../releases) page.
2. Put it in `%APPDATA%\EXILED\Plugins` (Linux: `~/.config/EXILED/Plugins`).
3. Restart the server. The config is generated on first start.

## Building from source
1. Install the [.NET SDK](https://dotnet.microsoft.com/download) (6.0 or newer). Visual Studio is not needed.
2. Install the SL dedicated server and EXILED (the build references their DLLs, nothing is downloaded except
   the .NET Framework reference assemblies).
3. Point the build at your server: set the environment variable `SCPSL_SERVER` to the dedicated server folder
   (default: `D:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server`).
4. Run `build.bat` (or `dotnet build -c Release`). The DLL is copied to `%APPDATA%\EXILED\Plugins` automatically.

### Optional: the "voices" sound
The *Sadness* drink plays SCP-939's whispering voices. That sound is Northwood's game audio, so it is **not** included in
this repository. To enable it, put the clip at `assets/voices.pcm` (raw 16-bit mono 48 kHz PCM) before building, e.g.
from the wiki's `TheVoices.mp3`:
`ffmpeg -i TheVoices.mp3 -ac 1 -ar 48000 -f s16le assets/voices.pcm`
Without it the plugin works normally, the drink just has no sound.

## License
[MIT](LICENSE)
