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
