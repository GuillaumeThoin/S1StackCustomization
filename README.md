# S1StackCustomization

A Schedule I mod that allows customizing item stack limits for all storable items in the game.

## What It Does

This mod discovers all storable items at runtime and lets players set custom stack sizes per item through a configuration file. The mod automatically creates an initial configuration with default values, which can then be manually edited to customize stack limits.

As of version 1.2.0, the mod also adds a "Stacks" app to the in-game phone (Main scene): items are grouped into foldable sections by the game's own item categories (e.g. Clothing, Agriculture), and within a section each item's stack limit can be edited with +/- steppers, typed directly, or reset to the game default. Changes save immediately to the configuration file and apply live. Item and category names follow the game's language settings.

## Compatibility

Verified against Schedule I **0.4.9f5** with MelonLoader **v0.7.5**, on both the Mono and IL2CPP runtimes. The configuration file format is unchanged between 1.0.1 and 1.2.0; existing `UserData/S1StackConfig.cfg` files remain valid. The "Stacks" phone app was introduced in 1.1.0 and refined in 1.2.0 (foldable category sections, solid app background).

## Installation

1. Install MelonLoader for Schedule I
2. Place the mod DLL in the Mods folder
3. Launch the game
4. Edit the configuration file at `UserData/S1StackConfig.cfg` to set custom stack limits

## Configuration

The configuration file is located at: `UserData/S1StackConfig.cfg`

Example entry:
```
[S1StackConfig]
ogkushseed = 50
```

Each line sets a custom stack limit for an item. The format is `item_id = stack_limit`.

## Multiplayer

Stack limits are applied per-client: each player's `UserData/S1StackConfig.cfg` only affects their own game session. Quantity synchronization between players is handled by the game itself (FishNet), so if players use different stack limits, stack sizes may appear inconsistent between clients. The mod does not modify save formats or any networked data.

## Building

The project is a .NET Framework 4.7.2 library built with a Visual Studio solution (`.slnx`) and a project file (`.csproj`). Both the Mono and IL2CPP targets are supported.

### Local setup

Game-specific paths are not committed to the repository. Before building, create a `local.props` file at the root of the repository by copying the provided template:
```
copy local.empty.props local.props
```
Then edit `local.props` and set the paths to your local Schedule I installation and MelonLoader files. `local.props` is listed in `.gitignore` and must not be committed.

### Compiling

Open the solution in Visual Studio (or run `dotnet build` from the repository root) and select the desired configuration:

- **Mono**: builds against the Mono MelonLoader assemblies
- **IL2CPP**: builds against the IL2CPP interop assemblies

The output is written to the `bin/` and `obj/` directories, which are ignored by Git.

## License

This project is licensed under the MIT License - see the LICENSE file for details.