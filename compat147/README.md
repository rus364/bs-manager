# Beat Saber 1.47.0 PC compatibility work

Experimental maintenance tools for a separate BSManager instance. The Mods screen adds a local BS147 button for 1.47.0. This build does not use the upstream auto-updater. Original BSManager installations remain separate.

## Packaging the local set

Use a separate private build directory. Place the trusted local archive BS147-Mods.zip in assets. Never commit that file. It contains exactly 19 Plugins/*.dll files, with no multiplayer test modules. For new builds, compute SHA-256 after reviewing the files and change the digest in src/main/services/mods/pack147.ts. Install the usual BeatMods prerequisites first. Close the game before importing. The button queues the set under IPA/Pending, refuses conflicting files and puts copies of replaced plugins in a new BS147-backup-* directory.

Use Node 24 and npm ci in the project root and release/app with lifecycle scripts disabled for a local webpack build. Run node -r ts-node/register/transpile-only compat147/test-pack.cjs assets/BS147-Mods.zip and then npm run build. For a local Windows build use the Electron version in package-lock.json, package release/app as resources/app.asar with native libraries unpacked, and copy the asset and build files specified by electron-builder.config.js. Do not publish the local archive or its dependencies. Keep a clean copy of the game and use a disposable test installation.

## Local build

Use PowerShell 7 on Windows. Copy this directory outside the repository to a new empty build folder. Check out the mod branches listed in sources.json into src/<repository name> under that folder. Fetch Git LFS assets for CustomAvatar. Extract Microsoft.Net.Compilers.Toolset 4.14.0 into roslyn and place the OpenVR and hand tracking dependencies in xr/Libs and xr/Plugins. Use legally obtained local files only.

- GameDir points at the 1.47.0 instance with BSIPA, the required BeatMods libraries and plugins.
- TestDir points at a separate 1.47.0 test instance including Libs/Mono.Cecil.dll and Unmodified/<project>.dll for the original plugins. These files supply the original embedded resources and manifest versions.
- LegacyProtobuf points to the protobuf-net.dll from the 1.40.8 installation for BetterSongSearch.
- Build.ps1 -GameDir $game -TestDir $test -LegacyProtobuf $proto -prep -names Heck,Chroma,NoodleExtensions,Technicolor,CustomAvatar,CustomFloorPlugin,Camera2,ImageFactory,PlaylistManager,BetterSongSearch,BetterPause,Tweaks55,BeatSaverVoting,MappingExtensions,MultiplayerCore,BeatTogether

The build uses local reference copies under refs. Never install those copies. Only review individual output plugins under bin. Keep logs, resources, response files, dependencies and binaries local. Embedded version labels may predate the port.

Run Legacy.ps1, BeatLeader.ps1 and SabersCore.ps1 in that order with -TestDir $test to create separate compatibility copies for the supported original plugin versions. BeatLeader.stage1.dll is intermediate. Verify the files before installation. Prefer the source build of Tweaks55 over the legacy fallback. Its patches initialized successfully. The behavior of individual settings still needs testing.

## Multiplayer

Keep MultiplayerCore and BeatTogether isolated. Desktop menu startup and packet registration are insufficient to establish lobby compatibility. The public status service advertises use_ssl=false. Run Check-PublicStatus.ps1 in the BeatTogether checkout for a read-only diagnostic. Treat HTTP metadata as untrusted. Do not send credentials over HTTP. The experimental client requires TLS for custom servers.

## Related work

Compared Camera2 URP setup with StevenTheDemon/CS_BeatSaber_Camera2 at b37a8af, search lifecycle with BeatSaber-Latest-Modpack/BeatSaber_BetterSongSearch at 82bad6b and status routing with FrozenAlex/MultiplayerCore at b010cce. All upstream projects retain their respective licenses.

Additional comparisons include BeatSaber-Latest-Modpack/CustomPlatforms c0dcb00 (save descriptors after scanning), BeatSaber-Latest-Modpack/BetterPause 13a9ee1 (RGBA), SamuraiKal/PlaylistManager 2002b1a (short grid offset) and BeatSaber-Latest-Modpack/BeatSaber_Tweaks55 ce7c89b (LateUpdate and analytics constructor).
