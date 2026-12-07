---
translation_of: PublicDocs/Manual/zh-cn/getting-started/install-upgrade-uninstall.md
translation_source_hash: sha256:da1adaaf8896bef75ca9355d4d8ff6a5931ff62e57f43d97b486bc310a4d9c98
---

# Install, Upgrade, and Uninstall the Framework

GoDoFramework is distributed as the complete `addons/godo_framework/` directory. Its editor plugin checks the environment, explicitly installs the single `GoDoRuntime` Autoload, and can add missing GoDo-owned `.csproj` rules after confirmation. It does not take ownership of input mappings, export presets, or game scenes.

This page covers adding a specific framework version to an existing Godot C# project, safely upgrading it, and removing it completely.

## Before installation

The target project needs:

- The Godot .NET version declared in the Getting Started requirements.
- Exactly one usable `.csproj` at the project root.
- At least one successful Debug C# build.
- .NET 10 for runtime targets, including Android builds.

Commit or back up the project first. Do not copy the framework workbench's `project.godot`, `.csproj`, solution, Demo, Verification, `.godot`, `bin`, or `obj` into the game project.

## 1. Copy the complete framework directory

Copy the versioned package directory to:

```text
res://addons/godo_framework/
```

Use the complete core ZIP instead of selecting only Runtime subdirectories that currently appear useful. The core package already excludes all `Integrations/`; Core, editor setup, and core modules remain an indivisible package boundary. Partial copying makes health checks, compilation, and future upgrades inconsistent.

GUIDE Input, Phantom Camera, and Friflo ECS adapters are separate overlay packages and still require their respective third-party dependencies. Finish core setup first, then install the dependency and overlay the required integration package at the project root by following the relevant guide:

- [Input and the GUIDE backend](../guides/input/index.md)
- [Main cameras and Phantom Camera](../guides/camera/index.md)
- [Batch Scene Data with Friflo ECS](../guides/friflo-ecs/index.md)

## 2. Enable the editor plugin

Open in Godot:

```text
Project Settings → Plugins → GoDo Framework → Enable
```

Enabling the plugin only adds the top-level `GoDo Framework` menu and editor tools. It does not write an Autoload. The plugin uses GDScript, so its setup window should open even before the C# assembly is built.

If the plugin does not appear:

1. Confirm the exact directory is `addons/godo_framework/`.
2. Check that `addons/godo_framework/plugin.cfg` exists.
3. Inspect Godot editor output for GDScript loading errors.
4. Make sure the package was not copied as a nested `addons/godo_framework/godo_framework/` directory.

## 3. Complete a C# build

The target project must own its C# solution. Generate it through Godot's C# project tooling, then complete one Debug build.

The framework does not automatically:

- Create `.csproj` or solution files.
- Change the assembly name or target framework.
- Add NuGet packages.
- Copy build configuration from the workbench repository.

Use **Project configuration → C# project** to inspect optional integrations and Release Debugger trimming. For a single standard project, preview and confirm `<Import Project="addons/godo_framework/GoDo.props" />` during first-time setup. Existing inline rules remain supported. The installer creates a `.godo-backup` without overwriting a previous backup. Multiple projects, central package management, a non-Godot SDK, and conflicting rules remain read-only.

Setup reports an error when the root has no `.csproj`, has several `.csproj` files, has no built Debug assembly, or contains framework source newer than that assembly.

## 4. Run the health check

Open:

```text
GoDo Framework → Open GoDo Framework... → 项目配置 → Runtime → Open Runtime Setup...
```

The window checks, in order:

1. Godot version.
2. Framework Runtime scene completeness.
3. C# environment and build output.
4. Duplicate framework copies or Runtime paths.
5. `GoDoRuntime` Autoload state.

The health check is read-only. Fix every error before installing Runtime. Understand each warning instead of manually bypassing checks to enable the button.

## 5. Install Runtime explicitly

After all checks pass, click **Install Runtime**. The plugin installs:

```text
Name: GoDoRuntime
Path: res://addons/godo_framework/Bootstrap/GoDoRuntime.tscn
```

It rechecks actual state before installation and reads project configuration again afterward. A correct existing installation is not written twice.

On success, the message area shows `GoDoRuntime 安装成功。` (installation succeeded) and the window status changes to `已正确安装` (installed correctly). If it shows `安装调用已完成，但复查未通过` (the call completed but rechecking failed), do not add another Autoload manually. Keep the current check results, inspect the Godot editor output for project-configuration or write errors, fix them, then select **重新检查**.

Do not manually add another Runtime under **Project Settings → Globals/Autoload**. If another Autoload owns the name, or another name points to the same Runtime scene, the plugin reports the conflict without overwriting or deleting it.

## 6. Verify the installation

Confirm that:

- All core Setup checks pass.
- The Autoload list contains exactly one `GoDoRuntime`.
- The C# project rebuilds without errors.
- Required services are available after game startup.

Minimal verification code:

```csharp
using Godot;
using GoDo;

public partial class FrameworkProbe : Node
{
    public override void _Ready()
    {
        IProcedureService procedures = Services.Get<IProcedureService>();
        ISceneService scenes = Services.Get<ISceneService>();
        LogHub.Info("GoDo runtime is ready.", "Game.Boot");
    }
}
```

Remove the temporary Probe afterward. The game entry point starts its first Procedure; game and test scenes must not instantiate GoDoRuntime again.

## Install optional integrations

Enable integrations only after core setup. Each has an independent health check and should not be forced into compatibility by editing third-party source.

| Integration | Setup entry | Required by core |
|---|---|---:|
| GUIDE Input | The `Editor Extensions → GUIDE Input` management page in the unified window | No |
| Phantom Camera | The `Editor Extensions → Phantom Camera` management page in the unified window | No |
| DataTable | The standalone `数据表` entry below Project Configuration | No; development-time tool |

Disabling or omitting an optional integration does not change core GoDoRuntime initialization. Game code must not reference an integration type that is not installed.

## Upgrade to a new version

Upgrade by replacing the complete directory, not by overwriting matching files. An incremental copy leaves source files removed by the new version, and Godot may still scan or compile them.

### Check Godot and framework compatibility first

GoDoFramework and Godot use independent version numbers. Each framework package declares its minimum and highest tested Godot versions in `addons/godo_framework/plugin.cfg`, and Setup displays both:

- A Godot version below the minimum, or from another major, is an error and blocks Runtime installation.
- A Godot version inside the tested range is normal.
- A newer Godot version from the same major produces a warning but remains usable. That combination has not completed regression testing for this framework version and is not treated as verified compatibility.

If an old framework reports that a new Godot version is untested, prefer upgrading to a GoDoFramework release that lists that Godot version as tested. If the framework cannot be upgraded yet, the project may still be opened, but complete the build, automated tests, and critical-scene regression before release. Do not edit `plugin.cfg` merely to hide the warning.

Recommended process:

1. Read the target release notes and check Godot/.NET, public API, and migration requirements.
2. Commit or back up the project, and ensure game code has not modified the framework directory.
3. Close Godot and every running game instance.
4. Remove the old `addons/godo_framework/` and copy the complete new directory to the same path.
5. Reopen Godot and wait for file scanning and C# project updates.
6. Complete a Debug build.
7. Open Setup and resolve every error and warning.
8. Regenerate DataTable and other outputs, then validate optional integrations.
9. Run the game project's automated tests and manually verify critical scenes.

If an existing project uses `res://addons/godo_framework/Core/GoDoRuntime.tscn`, replacing the complete framework directory preserves the registration. You can keep that path without reinstalling. Keep one `GoDoRuntime` Autoload per project.

### If game code modified the framework directory

Do not overwrite it and expect an automatic merge. Move game-specific changes into game code, an adapter, or an independent extension, then restore a clean framework package. Maintaining a private framework fork increases merge and regression cost for every upgrade.

### Roll back a failed upgrade

1. Close Godot.
2. Restore the complete framework directory and migration changes from the pre-upgrade commit or backup.
3. Remove outputs generated only by the new version and absent from the old one.
4. Reopen and build the project.
5. Run the old version's Setup and confirm Runtime path and uniqueness.

Do not continue with a mixed installation. Source, scenes, and generated code must come from one framework version.

## Disable temporarily or uninstall completely

Disabling **GoDo Framework** in the plugin list removes only editor menus and windows. It does not uninstall `GoDoRuntime`; the framework still initializes at game runtime.

For complete removal:

1. Open the unified window's 项目配置 → Runtime page, then open Runtime Setup.
2. Click **Uninstall Runtime** and confirm.
3. Confirm there is no exact `GoDoRuntime` entry in Autoload.
4. Disable GoDo Framework in the plugin list.
5. Close Godot.
6. Delete the complete `addons/godo_framework/` directory.
7. Remove or migrate every `GoDo.*`, generated-code, and optional-integration reference in game code.
8. Reopen and build, then clean remaining configuration owned by the game project.

After a successful removal, the message area shows `GoDoRuntime Autoload 已卸载，框架文件未删除。` If it shows `卸载调用已完成，但复查未通过` (the call completed but rechecking failed), keep the framework directory and inspect the checks and editor output. Disable the plugin and delete the directory only after the exact Autoload entry is gone.

The uninstall button removes only the `GoDoRuntime` Autoload when it points to the framework's current or legacy path. It refuses if the path differs, either framework path is registered under another name, or the project configuration cannot be read.

The plugin does not delete framework files, game scenes, resource manifests, saves, input mappings, or export presets. The project decides which game data should be removed.

## Common failures

- Install is disabled: inspect the earliest Setup error; common causes are a missing Debug build or an incorrect `.csproj` count.
- Runtime name conflict: another Autoload uses `GoDoRuntime`; establish ownership before changing it.
- Duplicate Runtime path: another name points to the same scene; keep one registration.
- Old types still compile after update: incremental copying left removed files; restore, then repeat a complete-directory replacement.
- Framework still runs after disabling the plugin: disabling editor tools does not uninstall the Autoload.
- The project fails after deleting the directory: game code still references GoDo types, or Runtime was not uninstalled first.
- An optional setup check is healthy but runtime behavior fails: a C# build and real-scene verification are still required; health checks are not complete functional tests.

After installation, continue with [Get Long-Lived Services and Publish Game Events](../guides/services-and-events/index.md), then follow the quick-start path through the first Procedure, scene, and UI.
