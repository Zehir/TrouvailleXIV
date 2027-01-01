## Agent skills

### Issue tracker

Issues live in GitHub Issues on `Zehir/TrouvailleXIV`, through the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

The five default triage labels: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.

## Table columns

`docs/columns.md` lists every column of the collection table: which collections have it, which lack it, what it holds and how it sorts.

- Update `docs/columns.md` in the same change whenever a column is added, removed, renamed, reordered, or shown for a different set of collections, and whenever what a collection puts in a shared column changes.
- Before adding a column, read `docs/columns.md`. If an existing column holds something similar, propose reusing it (showing it for one more collection, or widening what it holds) and let the user choose before creating a new one.
