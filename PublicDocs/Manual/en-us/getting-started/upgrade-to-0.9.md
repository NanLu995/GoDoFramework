---
translation_of: PublicDocs/Manual/zh-cn/getting-started/upgrade-to-0.9.md
translation_source_hash: sha256:ba8868a4ccdc262deff57d06e8e2a19f0e46e627b155865cddd88f951b6ec3bc
---

# Upgrade from GoDoFramework 0.8 to 0.9

Use this guide for a game already running 0.8. Keep the upgrade reversible by recording the framework replacement, regenerated files, and game code changes in the same commit.

## Replace the framework and integrations

1. Commit or back up the current project, and keep copies of older saves for regression testing.
2. Install the 0.9 core ZIP using the [full replacement procedure](install-upgrade-uninstall.md#upgrade-to-a-new-version). Update any GUIDE Input, Phantom Camera, or Friflo ECS adapter to the matching 0.9 package, and check the third-party versions in the [integration guide](../integrations/index.md).
3. Open the editor, wait for the scan, then run a Debug build and the GoDo Setup checks. Use one `GoDoRuntime` Autoload per project. An existing registration at `res://addons/godo_framework/Core/GoDoRuntime.tscn` still works after a full replacement.

The release gate runs on Godot 4.7.2 .NET and .NET 10. See the [installation guide](install-upgrade-uninstall.md) for Godot compatibility and platform verification.

## Check generated data and saves

- **DataTable:** Use the 0.9 tool to regenerate the C# readers, manifest, and all `.gdtb` files from the same game data, then deploy them together. The runtime rejects a dataset containing tables from different generation batches. Verify that you can read the first game table, then test DataTable loading in an exported build. See [Building and Shipping Tables](../guides/data-tables/index.md).
- **Save and Settings:** Load copies of saves and settings from before the upgrade, save them again, and verify that they reopen. On Windows, use the same capitalization every time you access a slot. Version 0.9 rejects alternate spellings that resolve to the same file. Your game's codec still owns migration when game save fields change. See the [save guide](../guides/save/index.md).

## Verify game startup and shutdown

- **Startup:** Await <xref:GoDo.GoDoRuntime.WaitUntilReadyAsync*> before first accessing long-lived services. Handle startup exceptions at the game entry point and show an actionable error. A completed readiness task records the startup result. The host controls service access during shutdown.
- **Shutdown:** If the game owns its shutdown flow, finish saving and other work that needs framework services, then await <xref:GoDo.GoDoRuntime.StopAsync*> on the Godot main thread before quitting the scene tree. Exercise repeated close requests to verify that the game saves once. See [Your First Game Flow](first-procedure.md).
- **Background results:** Use <xref:GoDo.GoDoRuntime.InvokeOnMainThreadAsync*> for short, synchronous UI updates. If the view can close while work is in progress, pass a cancellation token tied to the game flow and check ownership again inside the callback. See [Services and Events](../guides/services-and-events/index.md).

Finally, use the target export to test startup, a scene change, essential input, saving and loading, and shutdown. This release was verified with a managed Windows export. Validate Native AOT and other platforms by exporting and running the consuming game on its target.
