# Cranium Crashout

3D dungeon crawler made in Unity. You play a skeleton knight whose head can fall off and be thrown.

## Setup

- **Unity version: 6000.6.5f1.** Install exactly this version via Unity Hub, so scene and settings files don't get upgraded by a different version.
- **After cloning, run once** in PowerShell from the repo root:

  ```powershell
  .\Tools\setup-git-unity.ps1
  ```

  This registers Unity Smart Merge (UnityYAMLMerge) for scenes, prefabs and other Unity files, and enables Git LFS for images, models and audio. If Unity is installed somewhere else, pass the path:
  `.\Tools\setup-git-unity.ps1 -UnityYamlMergePath "<path>\UnityYAMLMerge.exe"`

  If PowerShell blocks the script, run it with
  `powershell -ExecutionPolicy Bypass -File .\Tools\setup-git-unity.ps1`

### Line endings

Unity files (`.unity`, `.asset`, `.meta`, ...) are always checked out with LF line endings, the same as Unity saves them (set in `.gitattributes`). Copies checked out before this rule may still have CRLF, and then Unity's settings files show up as changed with an empty diff. To fix that once, close Unity and run in PowerShell from the repo root:

```powershell
.\Tools\fix-line-endings.ps1
```

It only rewrites Unity files that still have CRLF, and stops without changing anything if one of them has uncommitted changes. Add `-DryRun` to only see which files it would rewrite.
