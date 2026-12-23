# Beat Saber PC 1.47.0 source index

These are experimental ports. Use a separate instance and keep backups. See [build and packaging instructions](README.md). The local 19-plugin archive excludes MultiplayerCore and BeatTogether. A successful menu launch does not establish online compatibility. No game files or mod binaries are distributed here.

| Project | Source snapshot | Upstream base |
| --- | --- | --- |
| BeatSaber_BetterSongSearch | [Git commit](https://github.com/rus364/BeatSaber_BetterSongSearch/commit/490f1376a40e612467fa24937dd2abcb98e6ab37) | [946bde49](https://github.com/kinsi55/BeatSaber_BetterSongSearch/commit/946bde49793445f7f173ec8a040a9d86a963bcb6) |
| BeatSaber_Tweaks55 | [Git commit](https://github.com/rus364/BeatSaber_Tweaks55/commit/31a4afcf1a3040bb29403a8418b5eff2d94eca38) | [3b235604](https://github.com/kinsi55/BeatSaber_Tweaks55/commit/3b235604acbde4cca681fbf9c92a02f9dc693087) |
| BeatSaberCustomAvatars | [Git commit](https://github.com/rus364/BeatSaberCustomAvatars/commit/483dc1395e1b37bc390f4180070df6a98418461b) | [73c26c3b](https://github.com/nicoco007/BeatSaberCustomAvatars/commit/73c26c3be33dae26a8f2771fae725529a09e6b04) |
| BeatSaverVoting | [Git commit](https://github.com/rus364/BeatSaverVoting/commit/54bc9c775258c770c7a588ecfb80f6ed265e024c) | [5616be4e](https://github.com/Top-Cat/BeatSaverVoting/commit/5616be4efe4ebf6103a19205b0980943b75f1c7d) |
| BeatTogether | [Git commit](https://github.com/rus364/BeatTogether/commit/123048baa5fd30d50637c7608314afc48e8c8795) | [82fd4a48](https://github.com/BeatTogether/BeatTogether/commit/82fd4a48370ccd33e66ab5280e4c7a84447a38c0) |
| BetterPause | [Git commit](https://github.com/rus364/BetterPause/commit/95a21b3252c10ace0440d93f76785f36f8876225) | [7bfb2a3f](https://github.com/Futuremappermydud/BetterPause/commit/7bfb2a3f343625b4d3804573de159c072df4a20e) |
| CS_BeatSaber_Camera2 | [Git commit](https://github.com/rus364/CS_BeatSaber_Camera2/commit/4df62789bc047ec0cf2abb642e4c0d9e49126f85) | [ee82cfdc](https://github.com/kinsi55/CS_BeatSaber_Camera2/commit/ee82cfdccf432a00692fad46d32489768942571a) |
| CustomPlatforms | [Git commit](https://github.com/rus364/CustomPlatforms/commit/34eb1ea8ef753e64e2d864ec51bbed34b57ea59b) | [c34ec995](https://github.com/qqrz997/CustomPlatforms/commit/c34ec9957787e0bd2765ad599592e6fa056d3ac6) |
| Heck | [Git commit](https://github.com/rus364/Heck/commit/eb2af70764e0b758f04f2d199b6c2ad9254f61e1) | [fb27877b](https://github.com/Aeroluna/Heck/commit/fb27877b40adbda980307603ffce171017d87144) |
| ImageFactory | [Source patch](patches/ImageFactory/ImageFactory.patch) · [License](patches/ImageFactory/LICENSE) | [ca7b5b90](https://github.com/DJDavid98/ImageFactory/commit/ca7b5b9078a2aa5ed2e0d86aead82ed15e7cabdc) |
| MappingExtensions | [Source patch](patches/MappingExtensions/MappingExtensions.patch) · [License](patches/MappingExtensions/LICENSE) | [1cfda038](https://github.com/Kylemc1413/MappingExtensions/commit/1cfda038a8cb707f07ef1a4e87dfa8c4c3b70b4c) |
| MultiplayerCore | [Source patch](patches/MultiplayerCore/MultiplayerCore.patch) · [License](patches/MultiplayerCore/LICENSE) | [400ba15a](https://github.com/goobwabber/MultiplayerCore/commit/400ba15ac05a59dfb215cb3af397a85367080225) |
| PlaylistManager | [Source patch](patches/PlaylistManager/PlaylistManager.patch) · [License](patches/PlaylistManager/LICENSE) | [7df198c8](https://github.com/rithik-b/PlaylistManager/commit/7df198c81877c87376995d4aea493fb1ab014866) |
| Technicolor | [Source patch](patches/Technicolor/Technicolor.patch) · [License](patches/Technicolor/LICENSE) | [4776c4ca](https://github.com/Aeroluna/Technicolor/commit/4776c4ca66a607af00164ad005b010721d610e16) |

## Restoring a patch

The patches contain compatibility changes made on 2026-12-23. Each is distributed under its own project's license, included alongside it. The original copyright notices apply. Keep the patch files byte-for-byte intact. In [sources.json](sources.json), commit IDs refer to local development history. The published commits consolidate changes and preserve the same source trees. Use the tree IDs to verify content.

Run in PowerShell 7 from this directory, using a new destination per project. Replace ImageFactory with the desired project name.

```powershell
$name = 'ImageFactory'
$entry = Get-Content sources.json -Raw | ConvertFrom-Json | Where-Object name -eq $name
$patch = (Resolve-Path "patches/$name/$name.patch").Path
if ((Get-FileHash $patch).Hash -ne $entry.patchSha256) { throw 'Patch digest mismatch' }
$dest = Join-Path (Split-Path (Split-Path $PWD.Path)) $name
if (Test-Path $dest) { throw 'Choose an empty destination' }
git clone --no-checkout -c core.longpaths=true $entry.upstream $dest
if ($LASTEXITCODE) { throw 'Clone failed' }
git -C $dest switch -c $entry.branch $entry.base
if ($LASTEXITCODE) { throw 'Checkout failed' }
git -C $dest apply --index --whitespace=nowarn $patch
if ($LASTEXITCODE -or (git -C $dest write-tree) -ne $entry.tree) { throw 'Tree mismatch' }
```
