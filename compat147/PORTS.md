# Beat Saber PC 1.47.0 source index

The compatibility branch in each fork is named `compat/bs-1.47.0`. This table pins the exact sources for build 1.47.0_38915. The [build guide](README.md) covers both the local 19-plugin package and the separate multiplayer pair.

| Project | Source snapshot | Upstream base |
| --- | --- | --- |
| BeatSaber_BetterSongSearch | [18c5f080](https://github.com/rus364/BeatSaber_BetterSongSearch/commit/18c5f080bd68a4a998df0e4366c12444c9f5e743) | [946bde49](https://github.com/kinsi55/BeatSaber_BetterSongSearch/commit/946bde49793445f7f173ec8a040a9d86a963bcb6) |
| BeatSaber_Tweaks55 | [4b9885f3](https://github.com/rus364/BeatSaber_Tweaks55/commit/4b9885f3dbbf12e838419bcf928553bf532fe76d) | [3b235604](https://github.com/kinsi55/BeatSaber_Tweaks55/commit/3b235604acbde4cca681fbf9c92a02f9dc693087) |
| BeatSaberCustomAvatars | [718d45bf](https://github.com/rus364/BeatSaberCustomAvatars/commit/718d45bf4f70389b211a4dcc78279e821baab89c) | [73c26c3b](https://github.com/nicoco007/BeatSaberCustomAvatars/commit/73c26c3be33dae26a8f2771fae725529a09e6b04) |
| BeatSaverVoting | [b6bacad4](https://github.com/rus364/BeatSaverVoting/commit/b6bacad44b43fef9be588ce13a14a8b10dc0f4b2) | [5616be4e](https://github.com/Top-Cat/BeatSaverVoting/commit/5616be4efe4ebf6103a19205b0980943b75f1c7d) |
| BeatTogether | [0548452b](https://github.com/rus364/BeatTogether/commit/0548452bc344e033b6a9d462dd683f2f99122f21) | [0dddcaf4](https://github.com/BeatTogether/BeatTogether/commit/0dddcaf45c842b705d3009b7f8aea1f3ed88fe47) |
| BetterPause | [b466dc57](https://github.com/rus364/BetterPause/commit/b466dc575b6594cd76b7de2fced1a49ba3e95651) | [7bfb2a3f](https://github.com/Futuremappermydud/BetterPause/commit/7bfb2a3f343625b4d3804573de159c072df4a20e) |
| CS_BeatSaber_Camera2 | [af50ef27](https://github.com/rus364/CS_BeatSaber_Camera2/commit/af50ef2768ad24e63b7f6d3c423ac39fc2ebcdb9) | [ee82cfdc](https://github.com/kinsi55/CS_BeatSaber_Camera2/commit/ee82cfdccf432a00692fad46d32489768942571a) |
| CustomPlatforms | [01056033](https://github.com/rus364/CustomPlatforms/commit/01056033a4b610d3c3358da5714ebd272bda5928) | [c34ec995](https://github.com/qqrz997/CustomPlatforms/commit/c34ec9957787e0bd2765ad599592e6fa056d3ac6) |
| Heck | [ba451d76](https://github.com/rus364/Heck/commit/ba451d76d06d17826ee17e4811e051ab86f9b35c) | [fb27877b](https://github.com/Aeroluna/Heck/commit/fb27877b40adbda980307603ffce171017d87144) |
| ImageFactory | [2f221459](https://github.com/rus364/ImageFactory/commit/2f221459651b9bd6439688e26203ab8f6f288b42) | [ca7b5b90](https://github.com/DJDavid98/ImageFactory/commit/ca7b5b9078a2aa5ed2e0d86aead82ed15e7cabdc) |
| MappingExtensions | [70594c3a](https://github.com/rus364/MappingExtensions/commit/70594c3a9812c2ecee40d32017343e1f692912e2) | [1cfda038](https://github.com/Kylemc1413/MappingExtensions/commit/1cfda038a8cb707f07ef1a4e87dfa8c4c3b70b4c) |
| MultiplayerCore | [0c9a8cf2](https://github.com/rus364/MultiplayerCore/commit/0c9a8cf2ccb6dd6a9dec5a38f39815037325cc36) | [ccbaf717](https://github.com/goobwabber/MultiplayerCore/commit/ccbaf7173cb663bbdc3b8167dff89ee8a2a540c8) |
| PlaylistManager | [b86c8b9a](https://github.com/rus364/PlaylistManager/commit/b86c8b9a52ffb5a5271e1de7959699b98e30c337) | [7df198c8](https://github.com/rithik-b/PlaylistManager/commit/7df198c81877c87376995d4aea493fb1ab014866) |
| Technicolor | [c2dfe266](https://github.com/rus364/Technicolor/commit/c2dfe266075291b3a821c39c243883b71c295c63) | [4776c4ca](https://github.com/Aeroluna/Technicolor/commit/4776c4ca66a607af00164ad005b010721d610e16) |

## Restoring the source

Run this PowerShell 7 example from the build directory containing sources.json. It checks the complete source trees before compiling. For projects with Git LFS assets, install Git LFS before cloning.

~~~powershell
$ErrorActionPreference = 'Stop'
foreach ($entry in (Get-Content ./sources.json -Raw | ConvertFrom-Json)) {
    $dest = Join-Path $PWD "src/$($entry.name)"
    if (Test-Path -LiteralPath $dest) { throw "Choose an empty build directory for $dest" }
    git clone --no-checkout -c core.longpaths=true --single-branch --branch $entry.branch $entry.fork $dest
    if ($LASTEXITCODE) { throw "Clone failed for $dest" }
    git -C $dest checkout --detach $entry.commit
    if ($LASTEXITCODE -or (git -C $dest rev-parse 'HEAD^{tree}') -ne $entry.tree) { throw "Source mismatch for $dest" }
}
~~~

The patches directory preserves the earlier offline snapshots from December 23. Use the commits above for the current build. All projects retain their respective licenses.
