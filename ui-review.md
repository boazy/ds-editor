# Dark Sun Editor UI/UX review

## Executive assessment

The editor has a distinctive Dark Sun identity, a clear three-step workflow, and an explicit save action backed by a strong backup promise. The Wake of the Ravager baseline also demonstrates that the party portraits, paper-doll inventory, item art, and extracted labels can form a compelling editor rather than a generic database form.

The current experience is not yet safe or accessible enough for a save-file editor. Two issues are release blockers:

1. Navigation and window close can discard in-memory edits without warning.
2. The editor does not keep the exact target save visible when the user presses **Save changes**.

Keyboard users can traverse the basic save-selection flow, but overlays do not behave as modals, many controls have no programmatic name, and the minimum window size conflicts with several fixed-width layouts. The visual system is strongest in the inventory and reader surfaces. It is weakest where small gray text, selected-row colors, raw implementation fields, and fixed geometry compete with the theme.

## Scope and evidence

Wake of the Ravager is the baseline for this review. Shattered Lands was encountered during initial installation and save-selection checks, but its editor experience is not treated as reviewed or as evidence of parity.

The review covered:

- Automatic game discovery and manual-location entry.
- Save selection, alternate save folders, and cache rebuild controls.
- Character, party funds, inventory, equipment, and item inspection.
- Item and associated-ability pickers.
- Keyboard traversal of the save-selection flow.
- Focus behavior in overlays.
- Implemented spell/psionic and reader layouts.
- Source-backed checks of navigation, dirty state, busy state, labels, fixed sizing, and keyboard handlers.

The application was exercised on macOS at approximately 1508 × 937 logical pixels. Source evidence comes primarily from `App.axaml`, `Views/MainWindow.axaml`, `Views/MainWindow.axaml.cs`, `ViewModels/MainViewModel.cs`, and `Controls/ItemSlotControl.cs`.

### Priority scale

| Priority | Meaning |
|---|---|
| P0 | Data-loss, wrong-target, or task-blocking risk. Resolve before release. |
| P1 | Major accessibility or workflow failure. Resolve in the next UI pass. |
| P2 | Significant friction, ambiguity, or layout weakness. |
| P3 | Polish that improves cohesion after the workflow is sound. |

## What already works

### The product has a recognizable identity

Stone, parchment, bronze, serif display type, extracted portraits, and pixel art establish a coherent world. The paper-doll inventory is the strongest signature element. It is specific to the game and immediately explains equipment placement.

### The top-level workflow is understandable

The sequence is legible: choose a game, choose a save, edit the party, then save changes. Detected installations and saves include useful secondary paths or filenames. Empty and failure states generally provide a next action in the status text.

### The party rail supports quick scanning

Portrait, name, and current/max HP give each party card enough identity to switch characters confidently. The selected character carries into the workspace heading.

### Save writes are explicit

No file is written until **Save changes** is used. The persistent backup message beside that button is valuable reassurance. The completion status reports the backup count.

### Standard focus indication is visible

The Fluent focus rectangle is easy to see on standard buttons. Arrow-key movement changes the selected save within the save list. A keyboard user can tab to **Load selected save** and activate it with Enter.

### The reader has a good reading model

The implemented reader uses a light parchment surface, generous 20 px text, 30 px line height, clear pagination, and labeled icon buttons. Escape, Left/Right, and Page Up/Page Down are handled explicitly in `Views/MainWindow.axaml.cs:67-89`.

## Priority findings

### P0 — Protect unsaved edits on every exit path

`SelectAnotherGame` and `LoadAnotherSave` clear the current session immediately (`ViewModels/MainViewModel.cs:196-232`). There is no dirty-state model, undo state, window-closing guard, or discard confirmation. Closing the window has the same risk because `MainWindow` has no closing handler.

A user can change several characters, select **Load another save**, **Select another game**, or close the window, and lose all in-memory work without a warning.

**Recommendation**

- Track a pristine session snapshot and an explicit `IsDirty` state.
- Guard back navigation, game switching, save switching, and window close.
- Offer **Save changes**, **Discard changes**, and **Keep editing**.
- Disable **Save changes** while pristine or saving.
- Add Cmd+S on macOS and Ctrl+S elsewhere.
- Restore `IsDirty = false` only after a successful write.

### P0 — Keep the exact save target visible at write time

Save cards show both a game-authored name and a filename, but the editor header drops the save identity entirely. Status messages use only `SelectedSave.DisplayName` (`ViewModels/MainViewModel.cs:585-592`). Wake can contain repeated names such as “Rest” for live state and `SAVE02.SAV`. After loading, the editor and **Save changes** button do not identify which one will be written.

This creates wrong-target risk in the most consequential action in the application.

**Recommendation**

Persist this identity in the editor header and save footer:

`Rest · SAVE02.SAV · Wake of the Ravager`

Show a distinct **Live state** badge when applicable. Change the primary action to an accessible name such as “Save changes to SAVE02.SAV,” while the visible label may remain **Save changes**. Include the same target in success and error messages.

### P1 — Make overlays true keyboard modals

The item and ability pickers are visually modal borders layered over a dark scrim, but they do not manage focus as modals. During review:

- Focus remained on an underlying tab or the **Advanced** menu after opening a picker.
- Tab moved into the obscured application instead of staying inside the picker.
- Escape did not close the item picker.
- Focus was not moved to the search field or restored to the invoking control.

The reader has explicit Escape and paging keys, but the source does not establish a focus trap or focus restoration.

**Recommendation**

Use Avalonia dialog/focus-scope behavior or implement the complete modal contract:

1. Move focus to search, or to the close button when no search exists.
2. Keep Tab and Shift+Tab inside the topmost overlay.
3. Close the overlay with Escape.
4. Prevent background controls from receiving pointer or keyboard input.
5. Restore focus to the invoking control after close or selection.
6. Expose a dialog role, accessible title, and description.

### P1 — Programmatically label every editable control

Visible labels are usually separate `TextBlock` elements rather than labels associated with their inputs. The save-directory text field appeared in the accessibility tree as an unnamed `textfield`. Numeric inputs have the same XAML pattern. Ability checkboxes contain no text; their names are rendered in adjacent text blocks. `ItemSlotControl` defines no automation name, and backpack slots receive an empty visual label.

A screen-reader user cannot reliably determine which value or item slot is focused.

**Recommendation**

- Associate each visible label with its input through Avalonia label/automation properties.
- Give current/max pairs complete names, such as “Clk’whrr current hit points.”
- Name every equipment and backpack slot with slot, occupancy, item, and position.
- Put ability names in checkbox content or bind `AutomationProperties.Name`.
- Give search fields explicit accessible names rather than relying only on placeholder text.
- Announce status changes with a polite live region; use assertive announcements only for failed saves or destructive errors.

### P1 — Reconcile minimum size with fixed layout geometry

The window declares `MinWidth="1050"` and `MinHeight="700"` (`Views/MainWindow.axaml:13-16`), but several children cannot fit:

- The save-selection panel has `Width="1080"` before outer margins.
- The inventory workspace uses fixed columns totaling 654 px, a 390 px inspector, and an 18 px gap before panel padding and the party rail.
- The reader has a fixed `Height="720"`.

The editor is effectively designed for the 1440 × 900 design size. At the advertised minimum, save selection, inventory, and the reader must compress, clip, or overflow.

**Recommendation**

Adopt adaptive layouts instead of a false minimum:

- At wide sizes, retain party rail, paper doll, and inspector columns.
- At medium sizes, make the inspector a collapsible drawer.
- At narrow supported desktop sizes, use a compact party strip and stack form sections.
- Size overlays with viewport margins and `MaxWidth`/`MaxHeight`; never set a fixed height larger than the minimum window.
- If adaptive work is deferred, raise the minimum to the smallest size that actually displays every task without clipping.

### P1 — Present busy state and prevent duplicate actions

`IsBusy` is set during load and save, but no view binds to it. There is no progress indicator, busy message, or command disabling in `Views/MainWindow.axaml`. Asset extraction changes status text, but the interface still appears actionable.

**Recommendation**

- Show a named progress state: “Loading SAVE02.SAV,” “Extracting artwork,” or “Writing backup.”
- Disable conflicting navigation and write actions while busy.
- Preserve read-only browsing where safe.
- Prevent repeated load/save invocation.
- Keep the current content visible during short work; avoid a full-screen spinner unless the whole application is unavailable.

### P1 — Separate safe editing from raw save-record editing

The item inspector exposes Object ID, Definition index, Priority, Name index, Icon override, and Special/spell ID alongside normal fields. **Change item ID** opens a complete object catalog that includes entries such as scenery and does not visibly filter by equipment-slot compatibility. Selecting a row mutates the item immediately. **Remove item** also mutates immediately, with no undo.

The default view therefore gives ordinary editing and reverse-engineering fields equal weight.

**Recommendation**

- Keep item choice, quantity, charges, bonus, value, and associated ability in the default inspector.
- Put record-level fields under an **Advanced raw properties** disclosure.
- Label raw mode as capable of producing game-invalid combinations.
- Filter the item picker by selected-slot compatibility by default; provide an explicit “Show incompatible objects” option for expert use.
- Show a before/after preview before replacing an item.
- Add session-level undo or an inline **Undo removal** action.

### P1 — Make item selection a complete, consistent replacement

The current action behaves differently depending on whether the slot is empty. For an existing item, `SelectItemChoice` changes the ID, definition, mapped name, readable text, and icon while preserving quantity, value, charges, bonus, priority, name index, icon override, and associated ability (`ViewModels/MainViewModel.cs:271-283`). For an empty Wake slot, it calls `CreateItem`, which copies all stored defaults from the selected catalog payload (`Services/GameDataCatalog.cs:94-137`).

The first choice into an empty slot therefore creates a catalog-default item, while a later choice in the occupied slot creates a hybrid of the new item and the old item's stored properties. The label **Change item ID** does not explain either behavior.

**Recommendation**

- Rename the action **Choose item…**.
- Place it immediately below the selected item summary, before **Calculated** and **Stored properties**, so it is visible without scrolling.
- On every selection, replace all item fields from the chosen catalog payload, including value, bonus, name index, charges, quantity, priority, icon override, and associated ability. Preserve only the destination slot and wire/record location required to write the replacement into that slot.
- Show the destination and replacement name in the picker header or a concise before/after preview.
- Keep manual Object ID editing in **Advanced raw properties** for the rare case that requires changing only the ID while preserving every other field.

### P1 — Fix selected-row contrast

The selected list style uses translucent `#D8666A69`, while row content remains parchment `#F1E6CF` or ash `#A9A49A`. Against the style's opaque RGB value, their calculated contrast ratios are approximately 4.43:1 and 2.21:1 before alpha compositing. The save filename and date use ash and become especially hard to read in the selected state. The final ratio varies with the panel and texture below it, so it must be measured after composition.

**Recommendation**

Change the surface and foreground as a tested pair. Either use a darker opaque neutral with a compliant light foreground, or replace the current selection with an opaque bronze surface and dark text. For example, `#252323` against `#B79A70` is approximately 5.86:1. Do not put dark text on the current translucent dark selection.

### P2 — Put actions where the user’s mental model expects them

The persistent **Save changes** action at the bottom-right is good. The surrounding navigation is not consistent:

- **Select another game** is a large top-right button inside save selection and editing.
- **Load another save** is at the bottom-left of the party rail.
- Party funds sit alone in the top-right of the outer header.
- Rare cache controls occupy primary space on the save-selection screen.
- **Choose item…**, associated-ability, and removal actions are below the fold inside a narrow inspector.

The result mixes navigation, session identity, party data, and maintenance actions across four distant regions.

**Recommendation**

Use one session header and one sticky action footer:

```text
[Back to saves]  Rest · SAVE02.SAV · Wake of the Ravager        [Party funds]
[Party rail]     [Character | Inventory | Spells]               [Inspector]
                 [Unsaved changes]              [Discard] [Save changes]
```

Move **Change game** to a breadcrumb or application menu. Move cache rebuilding under **Advanced**. Put **Choose item…** directly below the selected item summary and before calculated or stored properties. Keep secondary item actions in a sticky inspector footer rather than below its scrollable property form.

### P2 — Improve keyboard efficiency, not just reachability

Observed strengths and gaps:

- Standard buttons have a visible focus rectangle.
- Arrow keys move save selection.
- Enter does not activate the focused save row; the user must tab to **Load selected save**.
- The first tab stop is **Advanced**, followed by the escape action **Select another game**, before the main task controls.
- Picker rows are buttons nested inside list items. This creates competing selection and activation models.
- Equipment and backpack slots are individual toggle buttons with no implemented arrow-key grid or roving focus.
- There are no editor-wide save or search shortcuts.

**Recommendation**

- Make Enter and double-click load the selected save while retaining the explicit load button.
- Keep one focusable object per list row; do not nest a button inside a selectable list item.
- Use arrow keys within the party list, tabs, save list, and item-slot grid.
- Use a single roving Tab stop for the item grid, then arrow keys between slots.
- Add Cmd/Ctrl+S for save and Cmd/Ctrl+F to focus the active search field.
- Ensure Tab order follows the visual and task order.

### P2 — Make status and validation local to the action

Most errors and confirmations appear only in the bottom status bar. It is far from fields in the large window, is not implemented as a live region, and can be overwritten by item-selection descriptions. Numeric fields expose storage limits but not game-safe ranges or relationships such as current HP versus maximum HP.

**Recommendation**

- Show field validation beside the field and summarize it near **Save changes**.
- Keep persistent save state separate from transient hover/selection descriptions.
- Announce save failures and blocking validation to assistive technology.
- Distinguish typical game-safe ranges from expert raw ranges.
- Prevent saving invalid current/max relationships unless expert mode explicitly permits them.

### P2 — Reduce technical vocabulary in primary actions

“Change item ID,” “Definition index,” “record,” and “Special / spell ID” describe storage, not the player’s task. The item picker title **Choose an item ID** reinforces the implementation model. Catalog rows sometimes repeat the same ID in the title, subtitle, and right column.

**Recommendation**

Use **Choose item…**, **Choose ability…**, **Item value**, and other player-facing terms in the default interface. Keep object and record identifiers as secondary metadata or in advanced mode. Preserve the exact identifiers for expert users without making them the main action language.

### P3 — Make texture noise deliberate and game-faithful

The provided inventory and parchment references establish visual noise as part of the source material. The slot texture, illustrated paper doll, parchment texture, pixel art, and game-like typography are appropriate identity elements; flattening them into uniformly modern surfaces would lose the intended Dark Sun look. The design problem is not “too much texture.” It is whether each noisy surface matches a recognizable game reference and whether modern controls feel integrated with it.

**Recommendation**

- Retain the slot texture, paper-doll parchment, and reader parchment as canonical surfaces.
- Reproduce source texture and font noise where it strengthens recognition, using integer scaling for pixel assets when possible.
- Modernize spacing, hierarchy, focus, validation, and keyboard behavior without requiring flat visual styling.
- Give reader and inventory controls surface-specific skins derived from the game references rather than the global dark button treatment.
- Add local text outlines, shadows, or backing plates only where the final composited contrast fails.
- Use a game-faithful pixel or bitmap-style face for heritage surfaces when it remains legible; keep a modern workhorse face for dense editable forms.
- Reduce only unrelated texture stacking that obscures state or text. Do not remove the canonical slot and parchment textures.

## Screen-by-screen recommendations

### Game selection

Keep automatic discovery and path visibility. Replace the separate macOS app and folder choices with one **Choose game location…** action if the platform picker can support both. Keep manual path entry as a secondary expert option. Move the central panel higher or reduce the persistent brand header so the task begins closer to the top of the window.

### Save selection

Make the save list the dominant column. Collapse alternate-folder and cache options under **Save location** and **Advanced** disclosures. Add a clear **Live state** badge. Keep filename and modified time visible in every selected state. Label the primary action with the selected target, for example **Load Scale — SAVE01.SAV**. Support Enter and double-click.

### Character editor

The current grouping is understandable. Keep portrait, name, health, psionic points, experience, and ability scores. Add programmatic labels and relationship validation. Replace always-visible spinner arrows on large values with compact numeric fields that remain easy to type into. Show full ability names in tooltips or accessible descriptions for STR, DEX, CON, INT, WIS, and CHA.

### Inventory and equipment

Retain the paper doll, slot texture, and deliberately noisy game-art treatment as the signature surface. Keep the selected slot obvious, but distinguish keyboard focus from selection. Label backpack positions visibly on focus/hover and always in accessibility output. Put **Choose item…** directly below the selected item summary and before calculated or stored properties. Choosing an item must replace the complete stored item payload consistently. Hide manual raw fields by default, filter choices by slot, and show incompatibility warnings before replacement.

### Spells and psionics

The implemented search and category/level grouping are sound foundations. Avoid opening every nested group by default when the list is large. Show counts and preserve expansion state per session. Give each checkbox the ability name as its accessible label. Provide filters for learned/all and spell/psionic views before adding bulk actions.

### Item and ability pickers

Use real modal behavior. Focus search on open, make every result a single full-width row, use arrow keys to move, Enter to choose, and Escape to cancel. Keep technical IDs in a consistent secondary column. Show the current value and selected slot in the picker header so the consequence is clear.

### Reader

Retain the parchment texture and its game-like visual noise. The current page buttons use bold Inter text glyphs inside 56 × 44 translucent brown rectangles; the glyphs are not optically centered and the filled background does not feel derived from the parchment reference. Replace them with centered vector icons or purpose-built pixel sprites in equal square targets. Anchor them symmetrically to the parchment edges or a balanced footer. Use no fill at rest, or a parchment/leather tab treatment designed specifically for the reader; reserve stronger backing for hover, focus, and pressed states. Keep the page indicator, keyboard hint, automation names, Escape/paging keys, and focus restoration. Replace fixed dimensions with viewport-relative maximums. If extracted text is incomplete, state that limitation inside the reader.

## Recommended implementation order

1. **Prevent lost and wrong-target edits**
   - Dirty tracking, exit guards, exact save identity, save shortcut, and target-specific status.
2. **Repair keyboard and screen-reader contracts**
   - Modal focus, Escape, focus restoration, labels, live status, list activation, and item-grid navigation.
3. **Make the layout honest and adaptive**
   - Resolve fixed widths/heights and verify every screen at the supported minimum.
4. **Reorganize navigation and advanced controls**
   - One session header, one sticky action footer, visible **Choose item…**, complete replacement semantics, and raw fields/cache controls behind disclosures.
5. **Refine the visual system**
   - Correct selected-state contrast, preserve canonical slot/parchment textures, redesign reader controls, simplify the persistent header, and make any modern controls belong to the game-derived surfaces.

## Acceptance checks for the next UI pass

- A keyboard-only user can launch, choose Wake of the Ravager, select a save, edit a character, replace an item, close the picker, and save without pointer input.
- Enter activates the selected save and picker result; Escape closes the topmost overlay.
- Focus never reaches obscured background controls while an overlay is open.
- Every text field, numeric field, checkbox, tab, list row, and item slot has a meaningful accessible name.
- Leaving or closing with unsaved edits always offers Save, Discard, and Keep editing.
- The editor always shows game, save name, filename, and live-state status next to the save action.
- Selected and focused states meet WCAG contrast requirements after compositing over final backgrounds.
- Save selection, inventory, and reader fit without clipping at every declared supported window size.
- Loading, asset extraction, and saving expose progress and prevent duplicate conflicting actions.
- **Choose item…** is visible above calculated/stored properties and always replaces the complete item payload from the chosen catalog entry.
- Reader navigation icons are optically centered, symmetrical, and use a reader-specific parchment-compatible treatment rather than the global button skin.
- Wake of the Ravager passes these checks before Shattered Lands is assessed for parity.
