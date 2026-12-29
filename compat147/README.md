# Beat Saber 1.47.0 PC compatibility work

## rus364 for Windows x64

Use the plus button in the sidebar, then select **rus364**. If the game is missing, sign in to Steam using the usual BSManager dialog. A licensed copy is required. For an existing installation you can also use **1.47.0 → Mods → rus364**. Close the game before installing.

The installer pins Steam 1.47.0 build 38915, BSIPA 4.3.8, 46 plugins, 43 library DLLs and 27 settings files. The SHA-256 list in src/main/services/mods/rus364/lock.json names every GitHub and BeatMods download. The installer checks each file before changing the game. Matching preferences are overwritten. Other preferences, personal scores, music and model files stay on the PC. The included local VR diagnostic plugin records timing information on disk. Online features and multiplayer need separate testing.

The r2 button reads 61 archives and six per-plugin corrections. The upstream DLLs for BeatLeader, BeatSaverDownloader, CustomWalls, Enhancements, SabersCore and SliceDetails come from the pinned packages. The matching forks supply the differences. MenuMusic, its SDK (including the pinned ChatPlexSDK submodule), the playlist library and ImageFactory come from the forks directly. Portable effects omit personal texture masks and audio. Existing verified full editions are retained. The BeatLeader preset keeps the last completed replay per player, map, difficulty and mode. A lower score can replace a higher one. The Head switch in standard replays controls the translucent headset.

For Windows builds use Node 24 and npm ci --ignore-scripts both here and in release/app. Run node compat147/test-pack.cjs --online and npm run build. The workflow in .github/workflows/rus364-manager.yml builds a separate unsigned Windows installer from these sources. No game files, mods archive, account data or private preview code are part of the installer.

## Local build

Use PowerShell 7 on Windows. Copy this directory outside the repository to a new empty build folder. Check out the mod branches listed in sources.json into src/<repository name> under that folder. Fetch Git LFS assets for CustomAvatar. Extract Microsoft.Net.Compilers.Toolset 4.14.0 into roslyn and place the OpenVR and hand tracking dependencies in xr/Libs and xr/Plugins. Use legally obtained local files only.

- GameDir points at the 1.47.0 instance with BSIPA, the required BeatMods libraries and plugins.
- TestDir points at a separate 1.47.0 test instance including Libs/Mono.Cecil.dll and Unmodified/<project>.dll for the original plugins. These files supply the original embedded resources. ImageFactory uses its source manifest and assembly version.
- LegacyProtobuf points to the protobuf-net.dll from the 1.40.8 installation for BetterSongSearch.
- Build.ps1 -GameDir $game -TestDir $test -LegacyProtobuf $proto -prep -names Heck,Chroma,NoodleExtensions,Technicolor,CustomAvatar,CustomFloorPlugin,Camera2,ImageFactory,PlaylistManager,BetterSongSearch,BetterPause,Tweaks55,BeatSaverVoting,MappingExtensions,MultiplayerCore,BeatTogether

The build uses local reference copies under refs. Never install those copies. Only review individual output plugins under bin. Keep logs, resources, response files, dependencies and binaries local. Embedded version labels may predate the port.

For an installation without BetterSongList, pass -WithoutBetterSongList to Legacy.ps1 to omit the optional bookmarks filter. Rebuild without the switch if you add BetterSongList later. Run Legacy.ps1, BeatLeader.ps1 and SabersCore.ps1 in that order with -TestDir $test to create separate compatibility copies for the supported original plugin versions. BeatLeader.stage1.dll is intermediate. Verify the files before installation. Prefer the source build of Tweaks55 over the legacy fallback. Its patches initialized successfully. The behavior of individual settings still needs testing.

## Multiplayer

Use [the pinned source trees](PORTS.md) and run the following command from this build directory with PowerShell 7 and Microsoft.Net.Compilers.Toolset 4.14.0.

~~~powershell
.\Build-Online.ps1 -GameDir 'C:\Games\BSManager\BSInstances\1.47.0' -Compiler '.\roslyn\tasks\net472\csc.exe'
~~~

Close the game. Copy bin/Plugins/BeatTogether.dll and bin/Plugins/MultiplayerCore.dll to the instance's Plugins folder. Save your existing configuration first, then copy BeatTogether.json into UserData. Both Steam players should select BeatTogether and use the same build and room code.

The custom BeatTogether endpoint uses HTTP without TLS. Matchmaking transmits a temporary Steam ticket over an unencrypted connection. Use a trusted network.

A single PC connected to a private room and entered gameplay on The Kill and Somewhere Out There on Expert. Two local processes also exchanged four types of MultiplayerCore packets. A match between two separate Steam accounts, a complete replay and score submission still need verification. Chroma keeps the shared multiplayer environment and skips edits that reference missing solo scenery.

## December 26 source refresh

The online pair incorporates the upstream chart checks and lobby fixes. The PC port retains the existing server selection, level startup and Heck integration. The new pair still needs a multiplayer playtest. The pinned PlaylistManager tree includes a separate library compatibility patch. Building PlaylistManager alone does not apply that patch.

## Related work

Compared Camera2 URP setup with StevenTheDemon/CS_BeatSaber_Camera2 at b37a8af, search lifecycle with BeatSaber-Latest-Modpack/BeatSaber_BetterSongSearch at 82bad6b and status routing with FrozenAlex/MultiplayerCore at b010cce. All upstream projects retain their respective licenses.

Additional comparisons include BeatSaber-Latest-Modpack/CustomPlatforms c0dcb00 (save descriptors after scanning), BeatSaber-Latest-Modpack/BetterPause 13a9ee1 (RGBA), SamuraiKal/PlaylistManager 2002b1a (short grid offset) and BeatSaber-Latest-Modpack/BeatSaber_Tweaks55 ce7c89b (LateUpdate and analytics constructor).
