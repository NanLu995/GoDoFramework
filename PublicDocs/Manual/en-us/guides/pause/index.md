---
translation_of: PublicDocs/Manual/zh-cn/guides/pause/index.md
translation_source_hash: sha256:21a6e1130e69410c06c69be4a3a44f87d04e0ac7235be45b40c33faa2f240b1c
---

# Coordinate Multiple Global Pause Requests

A pause menu, a results screen, and a debug panel can all need to pause the game. Give each one its own lease. Closing a screen releases that screen's request. The last release restores the original state.

## Install and hold a pause

Install the controller at game startup once the scene tree root can accept children. Share that instance with the menus and flows that pause the game.

```csharp
ScenePauseController pauses = ScenePauseController.Install(GetTree());

IDisposable menuPause = pauses.Acquire();
IDisposable resultPause = pauses.Acquire();

menuPause.Dispose();
resultPause.Dispose();
```

The game stays paused after `menuPause` is released. Releasing `resultPause` restores the state from before the first request. If the tree was already paused, it remains paused. Use `pauses.Acquire(this)` from a scene Node when its lease should end automatically as it leaves the tree. For a flow-owned lease, call `Dispose()` during flow cleanup.

If a menu needs to handle input during pause, configure it to process while the scene tree is paused. Use Scheduler's `RealTime` for a connection timeout or UI wait that should continue.

## Troubleshoot a game that stays paused

- Check whether another screen or flow is still holding a lease, or whether the tree was already paused before the first request.
- Replace direct writes to `SceneTree.Paused` during an active lease with lease acquisition and release, so each system's request is respected.
- Install the controller, acquire leases, and release active leases on the Godot main thread.

See <xref:GoDo.ScenePauseController> for the API contract.
