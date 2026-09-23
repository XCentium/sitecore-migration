# Behavior Checklist

This checklist maps the supported architecture to independently testable acceptance behavior.

## Verification status

Verified on September 20, 2026:

- SDK: 36 tests passed on each of `net481` and `net8.0`.
- Runtime: 65 tests passed on each target, including multilingual projection NDJSON, API boundary guards, remote-provider concurrency, timeout, cancellation, retry, diagnostics, and persisted-index reuse.
- YAML: 27 tests passed on each target, plus a complete 25,798-file corpus parse.
- CLI: 11 tests passed on each target, including versioned JSON errors and incompatible index inspection.
- The review-only plugin compiled against the SDK alone for `net481`.
- Both CLI hosts generated 3,974, 816, and 2,081 instructions for the three MGIC entries. Every result matched its golden baseline semantically, and scan versus protobuf output hashes matched exactly.
- Recorded reports live in `Verification/Mgic/verification-net481.json`, `verification-net8.json`, and `yaml-parser-benchmark.json`.

## SDK

- SDK-only attributed plugins compile for the supported plugin target.
- Query values distinguish path-scope, exclusion-scope, and combined filters.
- Path and exclusion scopes default to root plus all descendants, including when a returned fluent scope is discarded.
- Item instruction helpers prepopulate indexed identity and honor named overrides.
- Field projection is detached, deterministic, and context-free for published selection.
- Multilingual field projection covers latest-to-first, first-to-latest, and published-source normalization, including missing publication metadata and language filtering.
- The default instruction sink is not disposable; caller-owned sinks are asynchronously disposable.
- Projected multilingual fields are verified after serialization by parsing the published NDJSON and asserting exact field, language, target-version, `__SrcLang`, and `__SrcVer` values.

## Runtime

- Runtime wraps provider records in one synchronous in-memory query engine.
- Named repositories are opened before entry invocation and remain safe for concurrent reads.
- The job-scoped field cache supports hits, single flight, bypass, refresh, invalidation, and bounded LRU mode.
- Plugin and direct hosts produce equivalent output and diagnostics.
- Fatal provider-format faults prevent publication even when migration code catches the immediate exception.
- Output publication is atomic per file and reports partial multi-file commits accurately.

## YAML provider

- Physical `.yml` and `.yaml` headers are scanned deterministically and `.scindex` is ignored.
- Persisted locators remain inside the supplied corpus root.
- Full hydration, blob loading, list normalization, malformed input, and cancellation follow the provider contract.
- Concurrent reads remain correct with Runtime caching enabled, disabled, refreshed, or bypassed.

## CLI

- Canonical commands and aliases resolve to the same configuration.
- Repeated and comma-separated entries preserve caller order.
- Discovery, index inspection, `--check`, job files, JSON output, exit codes, and cancellation are stable.
- The compact MGIC command shape continues to work with a rebuilt SDK-only plugin.

## Reference validation

- The review-only migrations matched the captured golden NDJSON semantically.
- Media instructions and target-side routing metadata retain their wire contract.
- MGIC verification runs used only newly created guarded temporary output directories.
- The full MGIC corpus remains read-only during integration and benchmark runs.
