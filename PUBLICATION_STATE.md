# Publication state

## 2027-01-01 — Gil Ledger 1.2.0.4 published

- Public preview [v1.2.0.4](https://github.com/Roxyz0501/MarketLedger/releases/tag/v1.2.0.4) at `de6d3cbaa657eb396eaa41206387ea4fedb7afd7`. [ZIP](https://github.com/Roxyz0501/MarketLedger/releases/download/v1.2.0.4/MarketLedger-1.2.0.4.zip) 158,914 bytes, SHA-256 `51847185809258BE4EE722EFD46402EF53F91DB0D46BEEA94CD50766B51DD594`.
- Added the shared Commands tab after Settings with seven-language descriptions for `/gilledger` and `/marketledger`. Both open the same window without subcommands. The three shared files exactly match the templates. No external dependencies are defined, so Information stays hidden.
- [Validation](https://github.com/Roxyz0501/MarketLedger/blob/v1.2.0.4/VALIDATION.md) covered 4,754 offline checks including selector changes, tab order, glyphs and 14 exact copy results using an isolated clipboard callback. The Release rebuild had zero warnings and errors. The UI test host still emits MSB3246. Live-game operation and OS clipboard integration remain unverified.
- Verified public repository, PNG, downloaded ZIP and SHA256SUMS. The Japanese and English Punchline and Description matched the tagged source, ZIP and distribution entry. [Index commit](https://github.com/Roxyz0501/DalamudPluginRepo/commit/25b3467520686c3c4cc54d16d37daccf1a95970d) changed only MarketLedger and preserved 24 other entries. Verified the pinned and normal main URLs and all three download links after CDN refresh.

## 2026-12-12 — Gil Ledger 1.2.0.3 published

- Public preview [v1.2.0.3](https://github.com/Roxyz0501/MarketLedger/releases/tag/v1.2.0.3), source and tag `c9eb2095994f5f9911df1ab9541a5f35a181a568`. [ZIP](https://github.com/Roxyz0501/MarketLedger/releases/download/v1.2.0.3/MarketLedger-1.2.0.3.zip) 154,122 bytes, SHA-256 `2A2DEFC1BB6D7F8C76DE50D6607EDEC646749624DF5BDE357BE1A561CA2E9A5B`.
- Verified public repo, PNG, downloaded ZIP, manifest, checksum and all three links on the pinned index, refs/heads/main and normal main after CDN refresh. Shared index commit `5e96dcedc8009bda9210ad2ccedce3cae0921f2d` changed only MarketLedger and preserved 18 other entries.
- [Benchmarks and verification](https://github.com/Roxyz0501/MarketLedger/blob/v1.2.0.3/VALIDATION.md) on 60,000 synthetic purchases showed 600-day query time falling from 69.3487 to 53.2794 ms and recent sort from 2.2641 to 0.6596 ms. Next page went from 0.2592 to 0.3200 ms. Native history/graph CPU time per frame fell from 0.4875/0.2601 to 0.1388/0.0407 ms.
- All 4,267 offline checks passed. Release rebuild had zero warnings and errors. UI test host still emits MSB3246. Live game hooks, actual in-game frame times and physical SSD writes remain unverified.
- Shared templates, local Standard files and embedded common code matched starting hashes. Purchase confirmation, deduplication, database schema and durable writes unchanged. No live data or installed DLL was changed.

## 2026-11-23 — Gil Ledger 1.2.0.2 published

- Release: https://github.com/Roxyz0501/MarketLedger/releases/tag/v1.2.0.2
- Source: `2c72d462896c3b3d19491dca8fbc54387fbdc815`; ZIP 150,922 bytes; SHA256 `7F91F0FB0DD93F015DC9F8E77E0E9B245DCC41B1FCF77FDC4B744560462F1988`.
- Canonical StandardPluginInfo/StandardPluginTabs copied unchanged. External dependency definitions: zero. Null information callback hides the tab completely; no installed-plugin reads. Allagan Local is a consumer, not a dependency.
- Release build zero warnings/errors; 3,314 native UI/glyph/lifecycle checks passed. UI test host wildcard references emit MSB3246; live game remains unverified.
- Public repository, PNG icon, ZIP hash/manifest and pinned/normal main index verified. Shared index commit `608d4ee0d2ddc1ae1413ebb5fb029dd8b1a029e3`; only MarketLedger updated.


## 2026-10-25 — Gil Ledger 1.2.0.1 review fixes published

- Release: https://github.com/Roxyz0501/MarketLedger/releases/tag/v1.2.0.1
- ZIP: https://github.com/Roxyz0501/MarketLedger/releases/download/v1.2.0.1/MarketLedger-1.2.0.1.zip
- Source/tag: `ace6cc92a4c6f40f6a9e2e73d74eb87d401a3f3a`; ZIP 144,693 bytes, 11 allowlisted files; SHA-256 `0B70E3FC44D6054F82C51514A3482541A0DBF61F740224716864C1A07375EA06`.
- Fixed seven reproduced issue groups: shutdown CSV join after query faults; UI-context logout-flush deadlock; pending spending loss on automatic pause; CSV partial-file collision deletion; empty-export cancellation; invalid recovery IDs/timestamps/totals; Windows-calendar date filter mismatch.
- 4,252 checks passed: 872 core, 57 persistence, 3,312 native ImGui/glyph/lifecycle, 6 new core review and 5 new lifecycle/culture checks. Clean Release zero warnings/errors; canonical helpers match; source/DLL credential/local-path scans and package checks passed. See VALIDATION.md for reproductions and measured IO.
- Anonymous repository/icon HTTP200 (image/png), ZIP hash/manifest verified. Shared index `759bad7977f9899e0042b1e6f1e5dc1988e3db28`: commit-pinned and normal main URLs verified at 1.2.0.1; all 13 other entries preserved, including a concurrent new registration.
- Published under the project-wide continuing publication authorization dated 2026-10-23. Connector used for source/index/records, CLI for unsupported Release/assets and local Git sync. Public preview: live-game hooks, notifications, lifecycle and physical SSD IO remain unverified. No installed DLL or production data modified.


## 2026-10-23 — Gil Ledger 1.2.0.0 published

- Release: https://github.com/Roxyz0501/MarketLedger/releases/tag/v1.2.0.0
- ZIP: https://github.com/Roxyz0501/MarketLedger/releases/download/v1.2.0.0/MarketLedger-1.2.0.0.zip
- Source/tag: `cc3793df009677db862e0134db7771742a66e3f3`; ZIP 143,099 bytes, 11 allowlisted files; SHA-256 `0A111290BB2269A05B361BE3A3B0DCEB1A6CF98A035DB5CF98D6AA4901ABA017`.
- Changed-only 60-second settings saves, three valid backups and recovery, logout/Dispose flush, incremental daily transaction archive, canonical HistoryFiles tab and bounded retries/manual recovery. Existing SQLite reader compatibility and all-date queries retained.
- 4,241 synthetic/core/native-ImGui lifecycle checks passed; Release build zero warnings/errors. Live-game purchase detection/lifecycle and physical SSD writes remain unverified. Published as a public preview. No installed DLL replacement or production migration performed.
- Anonymous repository/icon HTTP200 (image/png), downloaded ZIP hash and 11-file manifest verified. Shared index commit `edd0dcc20835a705bea9dae6853a93c5ccc97fef`: pinned and normal main URLs both verified at 1.2.0.0; all 12 other entries preserved.
- User explicitly requested publication. GitHub connector used for source/index/state; CLI only for unsupported Release/assets and local Git synchronization.


## 2026-10-22 — Local persistence implementation (not published)

- Implemented the audit follow-up in this original task folder: changed-only 60-second settings saves, three valid backups, corruption recovery, date-partitioned immutable transaction files and the canonical HistoryFiles tab.
- Existing WAL/FULL SQLite remains the durable all-date index and Allagan Local reader endpoint; incremental archive checkpointing avoids rebuilding the compatibility database.
- See PERSISTENCE_IMPLEMENTATION.md and PERSISTENCE_VALIDATION.md for reader contract, measurements and remaining game-host verification.
- No production data migration or installed DLL replacement was performed. Public release and shared index remain at 1.1.0.0; no public repository changes were made for this audit follow-up.

## 2026-10-18 — Gil Ledger 1.1.0.0 public preview

- Updated at the user's request to support NPC spending and source filtering; renamed display name from Market Ledger to Gil Ledger. Existing InternalName, DLL, repository, config path and database retained for update compatibility. New command /gilledger; /marketledger remains an alias.
- Repository: https://github.com/Roxyz0501/MarketLedger
- Release: https://github.com/Roxyz0501/MarketLedger/releases/tag/v1.1.0.0
- ZIP: https://github.com/Roxyz0501/MarketLedger/releases/download/v1.1.0.0/MarketLedger-1.1.0.0.zip
- Source/tag commit: `8bc13bfe9f471ddecf108cf67dd0899027698b9b`.
- ZIP: 112,141 bytes; SHA-256 `DF857EF33748BC6155512E2378E9032022260075AE367C31C5F06A0A36F4C39C`.
- Ordinary NPC gil-shop requests are reconciled with wallet decreases and matching item gains. Unclassified decreases and exact observed retainer/FC deposits are separate categories. Default totals include confirmed market/NPC purchases only. Source filters apply to history, totals, graphs and CSV; unknown tax is not represented as zero.
- Schema 2 migration creates a pre-migration backup and classifies existing records as market purchases. Seven languages and byte-identical canonical tabs preserved. Event-driven bounded reconciliation; no balance/database polling and no business writes on browsing.
- Clean Release: zero warnings/errors; 774 core and 2,905 native ImGui/glyph/lifecycle checks passed. NuGet restore/audit metadata succeeded with network permission. Public ZIP allowlist, manifest identity/URLs and binary local-path/credential-pattern scan passed.
- Actual in-game purchases, NPC native hook/shop layout, inventory event timing, deposits and live font behavior remain unverified. Special currencies, exchange shops and buyback do not have detailed NPC receipts. Public preview limitations are explicit in README, manifest and Release notes.
- Anonymous public repository and PNG icon HTTP 200 verified. Public ZIP hash matched the local package. Shared index commit `96e7aa75e4a4a2da09f0774c9c7b08daeec7c709`: pinned and normal main URLs both HTTP 200 with Gil Ledger 1.1.0.0 and correct download links; all ten other entries preserved.
- Source/index/publication-record writes used the GitHub connector; CLI used only for unsupported Release/asset operations, repository description and local Git synchronization. No installed plugin DLL was replaced.

## 2026-10-18 — Market Ledger 1.0.0.0 public preview

- Published at the user's explicit request; new standalone plugin, author Roxyz0501, MIT, Dalamud API 15.
- Repository: https://github.com/Roxyz0501/MarketLedger
- Release: https://github.com/Roxyz0501/MarketLedger/releases/tag/v1.0.0.0
- ZIP: https://github.com/Roxyz0501/MarketLedger/releases/download/v1.0.0.0/MarketLedger-1.0.0.0.zip
- Source/tag commit: `c95ee85a2c2b3b3d43916f6e172e002e4d388045`.
- ZIP SHA-256: `D386B147058E281D1E1F0CBC8E2E012AD98979F99BA72B974A20A710D6B25C88`.
- Per-character confirmed market purchases, retainer names when observed, tax-exclusive/tax/inclusive amounts, search/filter, daily/monthly/cumulative spending graphs and filtered CSV export. Local-only SQLite storage; no companion plugin dependencies. Seven UI languages and exact canonical trailing tabs.
- Clean Release zero warnings/errors; 653 core and 2,468 native ImGui/glyph/lifecycle checks passed. Unchanged views perform zero DB reads/writes; uncached page navigation reads at most 100 rows. In-game purchase/tax/world-travel/live-font acceptance remains unverified and is disclosed in the public prerelease.
- Anonymous repository, PNG icon and ZIP HTTP 200 verified. Downloaded ZIP hash, eight allowlisted entries and manifest author/version/RepoUrl/IconUrl verified.
- Shared index commit: `9a6fad59087a74b6e1f98b36f135d8c832c89c3f`. Connector and anonymous commit-pinned URL verified nine entries and correct download links, preserving all eight existing entries. Ordinary main URL initially served a cached eight-entry index.
- Source/icon/index/record writes used the connected GitHub integration. CLI used only for unsupported repository creation and Release/asset publishing. No installed plugin DLL was replaced.
