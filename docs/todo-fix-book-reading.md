# Fix GPL book and scroll reading

## Status

Paused. The editor can load both installed games without hanging, but readable-item text is still produced by a bounded static scan rather than a GPL control-flow reconstruction.

The reader should not be treated as canonical for every extracted item. It is useful for simple, linear documents. It can join mutually exclusive branches, prompts, and dynamic substitutions into one sequence.

## What works

- Item-catalog loading is bounded by individual GPL function ranges.
- Local and same-file global callees are bounded by the next discovered sibling entry point, then by a decoded function end.
- Conditional early returns can reach a known forward continuation inside that bounded function.
- `BOOK` helper calls create reader page-control events.
- Cold installed-game catalog loading is covered by the opt-in integration project and completes quickly for both local installations.
- The default solution does not include the integration project.

## Known bad reconstructions

A fresh v48 static corpus review found five clear cases. The review is consistency evidence, not gameplay proof.

| Game | Object | Problem |
|---|---:|---|
| Shattered Lands | `2021` — Dagolar's Book | Trained and untrained reader outcomes, gender variants, and `Read the book?` prompts are flattened together. |
| Shattered Lands | `30046` — Keldar's Book | A standalone `{reader}` substitution is emitted before text about crossed-out names. |
| Shattered Lands | `30058` — Messenger's Scroll | Multiple likely state-dependent letters are emitted as one scroll; salutations and signatures become repeated `{reader}` placeholders. |
| Wake of the Ravager | `3121` — Book | Separate interaction outcomes are concatenated: `you promptly close the book.You turn to page 37.` |
| Wake of the Ravager | `30028` — Scroll | The illegible-text state and several readable route branches are emitted together; `Continue reading?` prompts are joined to directions. |

The most recent review found no clear exact or near-duplicate final pages. This does not prove branch correctness because the user-visible catalogue deduplicates pages.

## Do not use as an oracle

`docs/wake-of-the-ravager-books-and-scrolls.md`, if restored from history, is an unverified static transcription. It was generated from reverse-engineered data and reviewed by an LLM. It is not gameplay evidence and must not define expected page counts or page order.

LLM review can identify suspicious joins, duplicate sections, and orphaned substitutions. It cannot establish the original game's runtime behavior.

## Required implementation

Replace the remaining linear scan with a bounded GPL control-flow graph walker.

1. Decode instructions into basic blocks.
   - Split at entry points, branch targets, fallthrough offsets, returns, and exits.
   - Preserve instruction offsets as source provenance.

2. Traverse a single path with explicit frames.
   - Model local and same-file global calls with a caller return offset.
   - Model local/global return separately from `exit GPL`.
   - Guard revisits by program counter plus call context.

3. Model branch semantics.
   - Handle `if` (`0x3e`), `else` (`0x3f`), `ifcompare` (`0x27`), and returns as CFG successors.
   - Do not concatenate both arms of an unknown branch.
   - Only choose an affirmative `getyn` path after decoding the preceding accumulator expression and confirming nested `getyn` opcode `0x38`.

4. Track static string state.
   - Recover `LSTR` assignments from GPL string-copy operations when their source is static.
   - Keep unresolved dynamic values as explicit placeholders with provenance.
   - Do not invent character names, party lists, or quest state.

5. Render a selected coherent path.
   - Treat `BOOK`, `END`, `CLOSE`, and reader global strings as controls rather than prose.
   - Preserve explicit page boundaries.
   - Do not insert generic whitespace to hide a control-flow boundary.

## Validation

Keep installed-game tests opt-in only:

```sh
DARK_SUN_RAVAGER_DIR='/Applications/Dark Sun Wake of the Ravager.app/Contents/Resources/game' \
DARK_SUN_SHATTERED_LANDS_DIR='/Applications/Dark Sun Shattered Lands.app/Contents/Resources/game' \
dotnet test tests/DarkSunSaveEditor.IntegrationTests/DarkSunSaveEditor.IntegrationTests.csproj
```

The integration test must use a unique temporary cache root so it forces cold GPL extraction. It must remain outside `DarkSunSaveEditor.slnx`.

Before accepting a CFG implementation:

- Add synthetic fixtures for local/global calls, early returns, `if`, `else`, `ifcompare`, and `getyn`.
- Add installed-data regression assertions that test both inclusion and exclusion for `2021`, `3121`, and `30028`.
- Generate a provenance-preserving review corpus before final page deduplication.
- Re-run a consistency review for duplicate prose, contradictory states, malformed joins, and orphan substitutions.
- Treat any runtime-page claim as unverified until observed in the original game.
