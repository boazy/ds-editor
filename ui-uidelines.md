# Dark Sun Editor UI/UX guidelines

## Purpose

These guidelines define the design and interaction standard for future Dark Sun Editor work. Wake of the Ravager is the current reference experience. Do not assume Shattered Lands parity until its complete workflow has been reviewed separately.

In this document, **must** means required for release. **Should** means the default unless a documented product or platform constraint justifies an exception.

## Product context

The editor serves players who are changing rare, opaque DOS save files. The interface must make three facts clear at all times:

1. Which game and save will be changed.
2. Which edits are pending.
3. When the application will write to disk and how it will protect the original.

The primary job is safe, comprehensible save editing. Reverse-engineering data is valuable, but raw record fields must not dominate the standard workflow.

## Design principles

### Keep the target visible

The exact game, save name, filename, and live-state status must remain visible from load through save. A generic “editing journey” label is not enough for a write-capable tool.

### Keep edits reversible until save

Every in-memory change should be undoable. Any action that leaves the editor must protect dirty work. Backup creation protects files after a write; it does not protect unsaved work before a write.

### Use player vocabulary first

Primary labels should name things the player recognizes: item, spell, party funds, hit points, and save. Object IDs, record indices, and storage fields belong in secondary metadata or an explicit expert mode.

### Reproduce canonical game surfaces faithfully

The original interface is deliberately noisy. Slot textures, paper-doll parchment, reader parchment, pixel art, and source-like fonts may retain that noise when it makes the editor recognizable as Dark Sun. Modernize layout, focus, validation, and navigation without flattening the canonical surfaces. Any modern control placed on them must look intentionally integrated.

### Give every pointer action a keyboard equivalent

Keyboard access must be efficient, not merely possible after dozens of Tab presses. Lists and grids should use arrow keys. Overlays should follow the complete modal focus contract.

### Prefer safe defaults and explicit expert exceptions

Default ranges, item filters, and validation should protect game-compatible values. Expert raw editing may bypass those protections only through an explicit, persistent mode with clear consequences.

## Canonical workflow

Use one predictable progression:

1. **Choose game**
   - Detect installed games.
   - Offer one platform-appropriate location chooser.
   - Keep manual path entry secondary.
2. **Choose save**
   - Lead with the save list.
   - Distinguish live state from numbered files.
   - Keep alternate-folder and cache controls collapsed until requested.
3. **Edit save**
   - Keep current target and dirty state in the session header.
   - Use the party rail for character selection.
   - Use tabs for character, inventory, and abilities.
   - Keep contextual item details in an inspector.
4. **Save or leave**
   - Save only through an explicit action or shortcut.
   - Guard every dirty exit path.
   - Report the exact written target and backup result.

Do not introduce alternate routes that bypass target identification, dirty tracking, or the save guard.

## Application frame

### Session header

After a save loads, replace the large onboarding brand block with a compact session header:

```text
[Back to saves]  Rest · SAVE02.SAV · Wake of the Ravager  [Live state]  [Party funds]
```

Requirements:

- **Back to saves** belongs at the leading edge.
- Save name and filename are primary session identity.
- Game title is secondary but persistent.
- Live state uses text and shape, not color alone.
- Party funds belong with session/party data, not in an isolated corner.
- **Change game** belongs in the breadcrumb or application menu, not as a competing top-right button.

### Editing workspace

Use the same three regions across editor tabs:

```text
┌────────────┬────────────────────────────────────┬──────────────────┐
│ Party rail │ Active tab workspace               │ Context inspector│
│            │                                    │                  │
│            │                                    │                  │
├────────────┴────────────────────────────────────┴──────────────────┤
│ Pending-change summary                  [Discard] [Save changes]   │
└───────────────────────────────────────────────────────────────────┘
```

- Keep the party rail stable between tabs.
- Keep the active workspace as the largest region.
- Use the inspector only for the current selection.
- Keep inspector actions visible in a sticky footer.
- Keep save controls in a sticky application footer, not inside a scrolling tab.

## Adaptive layout

The application must support its declared minimum size without clipping or inaccessible off-screen actions.

### Wide: 1360 px and above

- Party rail, workspace, and inspector may remain side by side.
- The inventory paper doll may use the full illustrated layout.

### Medium: 1100–1359 px

- Reduce the party rail to compact cards.
- Move the inspector into a collapsible right drawer.
- Keep the active tab and save footer visible.

### Compact desktop: below 1100 px

- Use a horizontal or collapsible party selector.
- Stack form sections.
- Open the inspector as an in-window sheet.
- Preserve a minimum 24 px viewport margin around overlays.

Do not use fixed dialog dimensions. Use `MaxWidth` and `MaxHeight` relative to the viewport. The overlay body, not the whole application, should scroll when necessary.

If a layout cannot adapt, set the actual required minimum size and explain it. Never advertise a smaller minimum that clips supported tasks.

## Button hierarchy and placement

### Action classes

| Action class | Examples | Placement | Treatment |
|---|---|---|---|
| Primary commit | Save changes, Load selected save, Use selected game | Trailing edge of the relevant sticky footer | One high-emphasis button per region |
| Primary edit | Choose item… | Immediately below the selected item summary | Visible without scrolling; higher emphasis than raw properties |
| Secondary | Browse, Close, Cancel, Use game folder | Beside the related content or primary action | Neutral surface and clear border |
| Navigation | Back to saves, Change game | Leading edge or breadcrumb | Lower emphasis than editing actions |
| Destructive | Remove item, Discard changes | Separated from primary action | Danger label/color plus undo or confirmation |
| Maintenance | Rebuild cache, Clear all caches | Advanced menu or disclosure | Never compete with the main workflow |

### Placement rules

- Keep **Save changes** at the bottom-right of the editing frame.
- Place **Discard changes** immediately before save only when the session is dirty.
- Put **Back to saves** in the session header, not the party rail footer.
- Do not place navigation to another game beside the current character heading.
- Keep **Choose item…** directly below the selected item summary and before calculated or stored properties.
- Keep picker selection and cancellation in the same overlay.
- Keep secondary inspector actions in a sticky footer; do not hide them below a long property form.
- Keep one primary action per visual region.

### Label rules

- Use active verb + object: **Save changes**, **Choose item…**, **Remove item**.
- Use an ellipsis only when another step is required.
- Keep the same verb through action, progress, success, and error copy.
- Include the target in the accessible name for consequential actions.
- Avoid implementation terms in primary labels. Use **Choose item…**, not **Change item ID**.

## Dirty state and data safety

Every editor session must implement these states:

| State | Save action | Navigation behavior | Feedback |
|---|---|---|---|
| Pristine | Disabled | Leaves immediately | “No unsaved changes” is optional |
| Dirty | Enabled | Prompts before leaving | Persistent “Unsaved changes” indicator |
| Saving | Disabled | Conflicting navigation disabled | Named progress and target |
| Saved | Disabled until the next edit | Leaves immediately | Exact target and backup result |
| Save failed | Enabled after failure resolves | Prompts before leaving | Inline error plus announced status |

### Exit guard

Dirty back navigation, game switching, window close, and application quit must present:

- **Save changes**
- **Discard changes**
- **Keep editing**

The default focused action should be **Keep editing** when accidental loss is plausible. Escape must cancel the dialog and return to editing.

### Undo

- Field edits, item replacement, item removal, and ability changes should participate in session-level undo/redo.
- At minimum, an immediate destructive change must provide an inline **Undo** action.
- Undo history may clear after a successful save, but not when switching characters or tabs.

### Save result

A successful message must include:

- Save display name.
- Filename or live-state identity.
- Backup count.
- A way to reveal the backup location when practical.

A failed message must name the failed operation, target, reason, and next action.

## Keyboard contract

### Global shortcuts

| Shortcut | Result |
|---|---|
| Cmd+S / Ctrl+S | Save the dirty session |
| Cmd+F / Ctrl+F | Focus search in the active searchable view |
| Escape | Close the topmost overlay or cancel the current transient action |
| Enter | Activate the selected save or picker result; invoke a dialog default action |
| Space | Toggle the focused checkbox, slot, or disclosure |

Do not capture a shortcut while a text field needs it for normal editing.

### Focus order

- Tab order must follow visible reading and task order.
- The primary task should precede maintenance and escape navigation.
- Do not make every cell in a dense grid a separate Tab stop.
- Preserve a visible focus indicator with at least 3:1 contrast against adjacent colors.
- Distinguish focus, hover, selection, dirty state, and disabled state. Never reuse one outline for all five.

### Lists

- Tab enters the list once.
- Up/Down moves selection.
- Home/End moves to the first/last item.
- Page Up/Page Down moves by a visible page.
- Enter activates the selected result when activation is safe and expected.
- Keep the explicit primary button as an alternative.
- Use one selectable control per row. Never nest a button inside a selectable list item.

### Tabs

- Tab moves into or out of the tab set.
- Left/Right changes the active tab.
- The active tab exposes selected state programmatically.
- Focus should move to a predictable first control in the newly active panel only when the user explicitly enters it.

### Item-slot grid

Use roving focus:

- Tab enters the grid at the selected or first occupied slot.
- Arrow keys move spatially between equipment/backpack slots.
- Enter or Space selects the focused slot.
- The accessible name includes position, slot name, occupancy, item name, and selected state.
- A stable key should move between paper-doll equipment and backpack regions when spatial movement is ambiguous.

### Modal overlays

Every overlay must:

1. Expose a dialog role and title.
2. Move focus inside when opened.
3. Trap Tab and Shift+Tab.
4. Close with Escape.
5. Prevent background interaction.
6. Restore focus to the invoking control.

Searchable pickers should focus search on open. Arrow keys should move results without moving focus out of the search/list pattern. Enter chooses; Escape cancels.

## Accessibility

### Programmatic names and labels

- A visible label must be programmatically associated with its input.
- Placeholder text does not replace a label.
- Current/max pairs must have complete names, not two unlabeled numeric controls.
- Ability checkboxes must use the ability name as their accessible name.
- Images that identify a character or item need meaningful alternatives; decorative textures need none.
- Icon-only controls require an accessible name and tooltip.

### Status and errors

- Mark non-blocking status as a polite live region.
- Announce failed saves and blocking errors assertively.
- Keep field errors adjacent to the field and include them in the field description.
- Do not use the same status region for persistent save state and transient item descriptions.

### Contrast

- Normal text must meet 4.5:1.
- Large text and essential UI boundaries must meet 3:1.
- Selected, focused, hovered, disabled, and error states must be tested independently.
- Measure the final composited result over textures and translucent panels.
- Selected bronze rows must use a dark foreground; light parchment and ash text are not acceptable on bronze.

### Size and motion

- Pointer targets should be at least 44 × 44 logical pixels where space allows.
- Scrollbars must remain discoverable and operable.
- Animated item art must respect reduced-motion preferences.
- Animation must not be the only indication of selection or state.

## Visual direction

### Ground the design in the Dark Sun source UI

Use sun-bleached bone, dark volcanic stone, worn metal, caravan leather, and restrained psionic color. Treat the provided inventory slot treatment and book/scroll parchment as canonical references. Their texture, pixel detail, and visual noise are intentional identity, not defects to flatten.

The illustrated paper doll, textured slots, reader parchment, portraits, item art, and source-like typography may all carry the theme. Surrounding geometry and behavior can be modern, but modern controls must use surface-specific skins that belong on the game-derived material.

### Core palette

| Token | Value | Role |
|---|---:|---|
| Obsidian | `#202326` | Outer shell and deepest surface |
| Basalt | `#2F3437` | Form and inspector surface |
| Sunbone | `#F3E4C1` | Primary text |
| Dust | `#BDB5A7` | Secondary text |
| Dune gold | `#C89B5C` | Primary accent and selected surface |
| Psionic teal | `#67B7AA` | Focus, information, and psionic distinction |

The palette is a starting system, not a substitute for contrast testing. Use Obsidian text on Dune gold. Do not place Dust or Sunbone text on the gold selected surface without testing.

### Typography

Use no more than three roles:

- **Heritage/game UI:** A bundled, licensed pixel or bitmap-style face that matches the original game for display names, slot labels, section accents, and reader text when reading tests pass.
- **UI/body:** Inter or another highly legible workhorse face for dense forms, descriptions, validation, and controls that cannot remain clear in the heritage face.
- **Data:** IBM Plex Mono or Inter with tabular numerals for IDs and raw values.

Rules:

- Render pixel fonts at integer-scaled sizes where possible; avoid smoothing that blurs their intended forms.
- Do not substitute an unrelated fantasy serif when a source-like UI face is available.
- A noisy heritage face may remain in the reader if line height, line length, contrast, and sustained-reading tests pass.
- Use the workhorse face when the heritage face harms editable-form scanning or accessibility.
- Keep body text at least 14 px and secondary metadata at least 12 px with compliant contrast.
- Use tabular numerals for aligned numeric data.

### Spacing and surfaces

Use a 4 px base spacing system: 4, 8, 12, 16, 24, and 32 px.

- Use 16 px between related fields and 24–32 px between sections.
- Preserve the canonical slot and reader parchment textures, including deliberate visual noise.
- Keep editable control interiors readable, but skin controls to belong to the underlying game surface instead of dropping in the global button style.
- Use local text outlines, shadows, or backing plates only where final composited contrast requires them.
- Use one shadow depth for overlays and one subtle boundary for panels.
- Avoid decorative borders that do not communicate grouping, focus, state, or a recognizable source-UI motif.

## Content design

### Save identity

Always present a save in this order:

`Display name · filename or Live state · modified time`

Examples:

- `Scale · SAVE01.SAV · modified Aug 16 at 10:42 PM`
- `Rest · Live state · modified Aug 22 at 12:54 AM`

Do not report only “Loaded Rest” when multiple targets share that name.

### Field language

- Spell out unfamiliar terms at first use.
- Keep familiar game abbreviations such as HP and PSP, but provide accessible expansions.
- Use units in labels: **Value (cp)**.
- Put raw storage names in advanced mode and keep exact identifiers unchanged there.

### Errors

An error must answer:

1. What failed?
2. Which target was affected?
3. Why did it fail?
4. What can the user do next?

Use active, direct copy. Do not apologize or report only an exception message without context.

### Empty states

An empty inspector should direct the next action:

- `Neck is empty. Choose an item…`
- `No readable text was extracted for this item.`
- `No spells match “armor.” Clear search.`

Do not show blank values and inactive raw fields as though data failed to load.

## Component patterns

### Save card

Must include display name, filename/live badge, modified time, selected state, focus state, and a complete accessible name. Enter and double-click may activate it.

### Party card

Must include portrait, name, current/max HP, selected state, and a complete accessible name. Use arrow-key list navigation.

### Numeric field

Must include label, unit where applicable, accepted range, validation state, and keyboard typing. Show stepper buttons only when repeated single-step adjustment is useful.

### Item slot

Must show slot identity even when empty, expose occupied item details, and distinguish selected from focused state. Backpack positions need stable names such as **Backpack 1**.

### Context inspector

Show the player-facing summary first. Put **Choose item…** immediately below that summary and keep it visible without scrolling. Keep secondary edit actions sticky. Put raw properties in a collapsed advanced section. Never leave an empty inspector populated with meaningless labels.

### Searchable picker

Use a labeled search field, result count, one full-width selectable row per result, consistent metadata columns, and an empty-search message. Keep current value and destination slot in the header.

### Item replacement

**Choose item…** must have one stable contract. Every selection replaces the complete stored item payload from the chosen catalog entry, including value, bonus, name index, charges, quantity, priority, icon override, and associated ability. Preserve only the destination slot and wire/record location required to write the new item into that slot.

Changing only the Object ID while preserving other properties is an expert operation. Keep that field editable under **Advanced raw properties** rather than overloading **Choose item…** with two behaviors.

### Reader navigation

- Keep the canonical parchment texture and its visual noise.
- Use equal square targets with optically centered vector icons or purpose-built pixel sprites.
- Give previous and next controls the same size, inset, and vertical alignment.
- Use a transparent resting state or a reader-specific parchment/leather tab treatment; do not inherit the global dark button background.
- Provide distinct hover, focus, pressed, and disabled states without obscuring the parchment.
- Preserve the accessible names, Escape behavior, arrow/Page Up/Page Down shortcuts, page indicator, and keyboard hint.


### Status surface

Separate these concepts:

- Persistent target and dirty state in the session frame.
- Field validation beside fields.
- Transient success in a toast/status region.
- Blocking failure in an announced inline banner or dialog.

## Loading and performance feedback

- Bind busy state to visible progress and command availability.
- Name the current phase instead of showing an indeterminate spinner alone.
- Keep loaded data visible while artwork enriches asynchronously.
- Preserve list selection and scroll position when results update.
- Debounce expensive search enrichment and cancel obsolete work.
- Do not allow duplicate save or load commands while one is in progress.

## Lessons learned from the current application

### A visible overlay is not automatically a modal

A dark scrim and centered panel communicate modality to sighted pointer users, but focus movement, trapping, Escape, background blocking, roles, and restoration are separate requirements.

### Backup safety does not replace edit safety

Timestamped backups protect successful writes. They do not protect unsaved work, prevent wrong-target saves, or explain what will be written.

### A visible label is not automatically an accessible name

Adjacent text blocks look correct but may leave fields and checkboxes unnamed in the accessibility tree. Label associations must be implemented and verified.

### Selected-state colors need their own contrast test

A palette can pass on the default dark surface and fail badly when the same text is placed on a bronze selected row. Test every state pair after compositing.

### Fixed desktop windows still need adaptive design

A minimum window is a supported viewport. Every fixed panel, inspector, modal, and paper-doll column must fit or adapt at that viewport.

### Technical completeness can reduce task clarity

Exposing every decoded field demonstrates capability but makes ordinary item editing harder and riskier. Progressive disclosure preserves expert power while clarifying the safe path.

### Rare maintenance controls should not lead the workflow

Cache rebuilding is useful but uncommon. It belongs in Advanced or a disclosure, not beside the main save decision.

### Canonical noise is part of authenticity

Extracted portraits, item art, slot textures, reader parchment, pixel art, and source-like fonts all make the editor feel specific to Dark Sun. Noise is acceptable when it is traceable to the source UI and does not hide state or meaning. Modern clarity should come from stronger layout, centering, focus, hierarchy, and behavior rather than flattening those surfaces.

### A selection action needs one replacement contract

An action labeled **Choose item…** must not copy catalog defaults only for an empty slot and preserve stale properties for an occupied slot. The same choice must produce the same complete item payload every time. Keep rare ID-only editing explicit and manual.

## Definition of done for future UI changes

A UI change is complete only when all applicable checks pass:

- Exact game and save target remain visible.
- Dirty navigation is guarded.
- Save is enabled only for valid dirty work.
- Pointer and keyboard paths both work.
- Modal focus enters, stays, closes with Escape, and returns.
- Every interactive control has an accessible name and state.
- Status and errors are announced appropriately.
- Focus, selection, hover, and disabled states are distinct.
- Text and controls meet contrast requirements over final backgrounds.
- The change fits at every declared supported window size.
- Loading, empty, success, and failure states are designed.
- Raw save-record behavior remains in explicit expert UI.
- Canonical slot and reader parchment textures remain faithful to their source references.
- Reader navigation controls are optically centered and use a reader-specific treatment.
- **Choose item…** is visible above stored properties and always replaces the complete selected catalog payload.
- Wake of the Ravager behavior is verified before claiming Shattered Lands parity.
