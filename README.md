# Dark Sun Save Editor

A cross-platform Avalonia editor for save games from SSI's **Dark Sun: Shattered Lands** and **Dark Sun: Wake of the Ravager**.

The editor reads the original DOS game data to identify saves, item definitions, labels, portraits, and sprites. It does not include either game or any game assets.

## Features

- Detects Shattered Lands and Wake of the Ravager installations.
- Searches standard macOS and Windows installation locations.
- Accepts a game directory or macOS application bundle manually.
- Supports an alternate save directory for copied or cloud saves.
- Edits party members:
  - Name
  - Current and maximum hit points
  - Current and maximum psionic strength points
  - Experience
  - Strength, dexterity, constitution, intelligence, wisdom, and charisma
  - Known spells and psionic powers
- Edits party copper (`cp`) when the selected save contains a supported currency record.
- Displays and edits equipped items and backpack contents.
- Supports item replacement, removal, quantities, charges, bonuses, values, icon overrides, and associated abilities.
- Extracts portraits, body art, item sprites, spell icons, and game labels from the selected installation.
- Upscales sprites with xBRZ and caches extracted assets by game-data fingerprint.
- Displays statically extracted text for readable books and scrolls.

## Save safety

The editor writes directly to the selected save files only after **Save changes** is selected.

Before replacing a file, it:

1. Creates a timestamped backup beside the original file, such as `SAVE01.SAV.bak.20260823-121400`.
2. Writes the replacement to a new temporary file and flushes it to disk.
3. Atomically moves the temporary file over the original.
4. Restores already-replaced files from their backups if a multi-file save fails partway through.

The editor refuses to create a missing save file during an edit. Keep independent backups of important saves despite these safeguards.

## Requirements

- A complete installation of one of the supported DOS games.
- [.NET 11 Preview](https://dotnet.microsoft.com/download/dotnet/11.0).
- A desktop platform supported by Avalonia.

This repository pins `.NET 11.0.100-preview.7.26381.103` in `mise.toml`. With [mise](https://mise.jdx.dev/) installed, run:

```sh
mise install
```

## Run from source

```sh
dotnet restore DarkSunSaveEditor.slnx
dotnet run --project DarkSunSaveEditor.csproj
```

With mise, the second command is also available as:

```sh
mise run run
```

## Use the editor

1. Start the editor.
2. Select an automatically detected installation, or browse to:
   - The directory containing `DSUN.EXE`, `RESOURCE.GFF`, `GPLDATA.GFF`, and `CHARSAVE.GFF`; or
   - A macOS `.app` bundle containing the game below `Contents/Resources`.
3. Choose the game installation.
4. Use the game directory for saves, or select another save directory.
5. Select a numbered save or the live game state and load it.
6. Edit party members, inventory, equipment, abilities, or party money.
7. Select **Save changes**. The status bar reports how many timestamped backups were created.

Automatic installation discovery is implemented for macOS application bundles and Windows shortcuts. On Linux, select the game directory manually.

### Alternate Wake of the Ravager save directories

A Wake of the Ravager save directory must contain `CHARSAVE.GFF` alongside `DARKRUN.GFF` and any `SAVE##.SAV` files being edited. The editor rejects a copied or cloud-save directory without `CHARSAVE.GFF`.

### Shattered Lands saves

A new Shattered Lands game may not yet contain the decoded active-party records. Make at least one in-game save so the save state contains `SAVE/5` and `SAVE/6` records before editing it.

Shattered Lands support includes party attributes, money, active inventory and equipment,
learned spells, and psionic mastery. Saving updates the active `SAVE` records and the
matching `CHARSAVE.GFF` ability records.

Active-party inventory supports adding, replacing, and removing items. If a party entry
only has stored-character inventory in a fixed-size `CHAR` record, the editor permits
complete replacement of occupied slots and disables adding or removing slots. This
preserves the original record structure.

## Asset cache

Extracted sprites and labels are stored below the platform's local application-data directory in:

```text
DarkSunSaveEditor/cache/<game-data fingerprint>/
```

The fingerprint includes the installation path and metadata from relevant game-data files. Modified or replaced game data therefore receives a different cache directory.

Use **Advanced** to:

- Clear and rebuild the current game's sprite and label cache.
- Clear all Dark Sun Save Editor caches.

The save-selection screen can also force a cache rebuild immediately before loading a save.

## Known limitation: readable books and scrolls

Book and scroll text is extracted statically from GPL scripts. Simple linear documents are useful, but some items still combine mutually exclusive branches, prompts, or unresolved substitutions into malformed text.

Known cases and the required control-flow work are documented in [`docs/todo-fix-book-reading.md`](docs/todo-fix-book-reading.md). Do not treat extracted reader text or page counts as canonical game behavior.

This limitation affects the optional reader view. It does not change character, inventory, ability, currency, or save-write behavior.

## Tests

Run the default unit suite with:

```sh
dotnet test DarkSunSaveEditor.slnx --no-restore
```

Installed-game integration tests are intentionally in a separate project that is **not** referenced by `DarkSunSaveEditor.slnx`. They are never discovered by the default command.

Run them explicitly with both game directories supplied:

```sh
DARK_SUN_RAVAGER_DIR='/path/to/Wake of the Ravager/game' \
DARK_SUN_SHATTERED_LANDS_DIR='/path/to/Shattered Lands/game' \
dotnet test tests/DarkSunSaveEditor.IntegrationTests/DarkSunSaveEditor.IntegrationTests.csproj
```

The integration tests use unique temporary cache directories. They force cold game-data and readable-item extraction without changing the installed games or the editor's normal cache.

## Project structure

```text
Models/       Save, character, item, ability, and editor-session models
Services/     Game detection, GFF parsing, save codecs, assets, caching, and safe writes
ViewModels/   Editor workflow and commands
Views/        Avalonia desktop interface
Controls/     Inventory and equipment controls
Assets/       Bundled editor artwork
tests/        Unit and opt-in installed-game integration projects
docs/         Reverse-engineering notes and deferred work
```

## Development notes

The application targets `net11.0` with preview C# enabled. Major dependencies include Avalonia 12, CommunityToolkit.Mvvm, SkiaSharp, and XbrzSharp.

Game-format work should preserve unknown bytes and update every affected save record. Never validate save-writing changes against original saves without making separate copies first.
