# AGENTS.md

Notes for anyone, human or AI agent, changing this code. `README.md` covers what the program does; this file covers
how the code is put together and the rules that keep it working.

## What this is

An 835 remittance and denials workbench in C# on .NET 10 and Avalonia 11.3: it reads 835s (005010X221A1) and says
what each payment, claim and line means in plain words, checks that each 835 balances, and matches the claims billed
(837s or a charges list) to their payments and the payments to the bank's deposits, and flags lines allowed below the
person's fee schedule, keeps the denials as a worklist with deadlines, appeal drafts and corrected-claim changes, and asks about claims with
no answer (276/277, by file or in real time over CAQH CORE, off until turned on). It has an AI Chat (F12) and an MCP
server (`--mcp`, `--mcp --attach`, `--http`, port 8780); agents see people's details masked unless the person allows
otherwise.

## Commands

```bash
dotnet build AVARemittance.slnx
dotnet test AVARemittance.slnx
dotnet run --project src/AVARemittance [files or folders] [--real | --mask]
dotnet run --project src/AVARemittance -- --mcp --root samples     # the MCP server on stdio (--attach: the open window)
REMIT_LIVE_SERVER=http://localhost:11434 REMIT_LIVE_MODEL=qwen3:1.7b dotnet test --filter LiveModelTests
REMIT_SHOTS=$PWD/Screenshots dotnet test --filter Screenshots     # the README's pictures, headless (an absolute folder)
cd samples && python3 make_samples.py        # remakes the samples (deterministic: tests pin what each says)
python3 tools/make_codes.py [FOLDER]         # remakes Core/Codes/*.tsv from x12.org's pages (or saved copies)
```

`dotnet test | head` stalls: write the output to a file and grep it.

## Layout

- `src/AVARemittance.Core/`: no Avalonia.
  - `X12/`: `Segment`, `Delimiters`, `X12File`: X12 Explorer's (`~/RiderProjects/X12_820Explorer`), by way of
    AVAClaimScrubber and AVAEligibility, with the namespace changed. Fix them together.
  - `Codes/`: `CodeList` (CARC, RARC, 277 status category and status codes, from the `.tsv` files
    `tools/make_codes.py` makes from x12.org: the lists' own wording, usage notes left off, with start and stop dates),
    `RemitCodes` (the 835's own lists: BPR handling and method, CLP02 status, CLP06 filing, CAS groups and what each
    means for who pays, PLB reasons, DTM, REF, AMT and NM1 qualifiers).
  - `Remittance/`: `RemitModel` (`RemitFile`, `Payment`, `ClaimPayment`, `ServicePayment`, `Adjustment`, `Remark`,
    `ProviderAdjustment`; every item keeps the segments behind it; `ClaimState`; `Money`), `RemitReader` (the header
    to the first LX or CLP, N1 PR and PE, CLP loops, SVC loops, PLB), `Checks` (the balancing rules B1 to B7 and E1,
    each with an id, a why and a source), `Words` (each part in plain words, the same everywhere).
  - `Billing/`: `Table` (a CSV or Excel file read by its header names: the charges list, and later the bank statement
    and fee schedule), `Billed` (`BilledClaim`, `BilledLine`, `BilledFile`; `ClaimsReader`, an 837P or 837I as far as
    matching needs it: payer, subscriber or patient, CLM, SV1/SV2, DTP 472, REF 6R; `ChargesList`, one row per line).
  - `Matching/Matching.cs`: `Matcher` (by account at the same payer, then patient, date and charge; lines by REF 6R,
    then procedure, modifiers and date, or SVC06's billed code), `ClaimMatch` (the answers oldest first; `Standing`
    leaves out what a reversal took back; `BilledState`: paid, partly paid, denied, patient owes, reversed, no answer,
    paid twice; a split claim), `LineMatch`, `Reconciliation` (with `Unbilled`, the 835 claims nothing open billed,
    and the day waiting is counted to), `MatchWords`.
  - `Deposits/`: `Deposits.cs` (`BankStatement`: a CSV or Excel statement by its header names, or BAI2, 02 groups'
    as-of dates and 16/88 records, funds types S, V and D; credits only; the trace from the CCD+ addenda's TRN*1*, or
    a check number; `DepositMatcher`: by trace or check number, then amount within a week, then one deposit for
    several 835s; a difference the size of a PLB is named), `Posting.cs` (`PostingDay`: a day's received, posted,
    unapplied, adjusted, patients', recouped, added and deposited).
  - `Contracts/`: `FeeSchedule` (rates by payer, procedure, modifier and dates, or a percent of a basis's rates;
    `For(line)` says what it expects and which rows it rests on), `Underpayments` (U1 allowed below the schedule, U2
    the payer's own amounts don't agree, U3 a CO-45 larger than the schedule explains; reversed payments left out;
    `ByCode`).
  - `Denials/`: `Denials.cs` (`Classifier`: each adjustment's `WorkAction` from its CARC, group and remarks, and what
    to do in words; CO-45 and its kin and routine patient shares make no work; `Worklist.Build`: one `WorkItem` per
    claim and action, W01… sorted by deadline; `PayerLimits`, the person's JSON of appeal, corrected-claim and timely
    filing days; `WorkStore`, the state in remittance-work.json beside the 835s, keyed by payer, payer claim, lines
    and action), `Letters.cs` (the appeal draft as Markdown, HTML or Word, with [brackets] for what a person adds;
    a corrected claim's changes), `EligibilityRecheck.cs` (Check Eligibility Again: the open denials a fresh 271
    answers, CARC 22, 26, 27 and 31, as AVA Eligibility's appointment list, its header names plus Account and Denial;
    `LooksLikeOne` keeps the list from opening as a charges list; `FindProgram`, AVA Eligibility from the settings or
    the PATH).
  - `Status/ClaimStatus.cs`: `StatusRequest` (the 276, 005010X212: one transaction per payer, a subscriber loop per
    claim with DMG, TRN*1, REF*EJ, AMT*T3, DTP*472), `StatusReader` (277s: TRN*2, STC composites, REF*1K and EJ; the
    newest answer about a billed claim; what each category means to do), `StatusSettings`.
  - `Sending/`: `CoreConnectivity` (AVA Eligibility's: `Clearinghouse`, off until turned on, HTTPS unless on this
    computer; `CoreClient` with the payload type a parameter, here X12_276_Request_005010X212; `PasswordStore`, the
    password in an owner-only file: fix them together), `StatusRealTime` (one 276 per claim, each 277 saved).
  - `Privacy/Masker.cs`: people's details as agents see them: every name, member ID, account, payer claim, line
    control, check, trace and bank account number in the open files masked to its shape wherever it turns up, every
    date to its year (AVA Eligibility's with this app's files).
  - `FileKinds.cs`: what a file is read as, by its content, for the window, the agents' list and the headless server.
  - `Reports/`: `PostingReport` (the posting summary) and `DenialsReport` (the worklist), HTML or Excel, people's
    details through a mask (every free-text column too: a "what to do" names the payer's claim number).
- `src/AVARemittance/`: the window, built in code (`MainWindow.cs`: the list, the Remittance tab, the Checks tab and
  the segments; `MainWindow.Claims.cs`: the Claims tab, matching again whenever a file opens or closes;
  `MainWindow.Deposits.cs`: the Deposits tab and Export the Posting Summary; `MainWindow.Contracts.cs`: the
  Underpayments tab and the tolerance; `MainWindow.Denials.cs`: the Denials tab, recording what was done, the drafts
  and Export the Denials; `MainWindow.Status.cs`: the Claim Status tab, Write the 276, the clearinghouse and Ask Now
  (asks first);
  `MainWindow.Parts.cs`: the hooks later parts fill; `Settings.cs`: the settings file, in
  `MainWindow.SettingsFolder`, which tests point at a temporary folder).
- `src/AVARemittance.Mcp/`: the MCP server, no Avalonia. `RemittanceTools.cs` (31 tools; handles R01 payments, C01
  claims, B01 billed claims, W01 denials, D01 deposits, P01 patients; `Finish` masks every string of every answer
  unless values are allowed), `RemittanceTools.Orchestration.cs` (batch, steps files, checkpoints of what's open and the
  view), `Hosting.cs` (`ViewState`, `IExplorerSession`, `HeadlessSession`, which makes the same readings the window
  does), `RemittanceServer.cs` (the instructions), `Recipes.cs` (8). `LiveListener`, `LiveBridge`, `NetworkListener`,
  `McpCommandLine`, `Workspace` and `Json` are AVA Eligibility's with the names changed: fix them together.
- `src/AVARemittance/`'s AI side: `MainWindow.AI.cs` (the AI menu, the chat's dock, the view as agents see and set it),
  `MainWindow.Agents.cs` (the doors, `AgentsSeeRealValues`), `Agents/` (`Chat/` and `ChatPanel.cs`: copies of AVA
  Modeler's chat, by way of AVA Eligibility, with this app's wording; `LiveAgents.cs`, `AgentMain.cs`,
  `AgentSettings.cs`), `ViewPainter.cs`.
- `tests/AVARemittance.Tests/`: xUnit v3 on Avalonia.Headless. `Agents/AgentTests` (every tool, the no-leak test, every
  recipe, the chat on `FakeModelServer` and `FakeMessagesServer`), `LiveAgentTests` (the doors), `LiveModelTests`
  (opt-in), `MockClearinghouse` (the only clearinghouse tests talk to).
- `samples/`: an invented clinic's 837Ps and the 835s its two invented payers sent back, from `make_samples.py`; each
  claim has one situation planted (see `CLAIMS` there); `charges/` the same claims as a charges list; `bank/` the
  November bank statement as CSV and BAI2 (see `BANK`); `contracts/` the fee schedule (see `FEES`) and
  the payers' limits (see `LIMITS`, invented and labelled so); `status/` the 276 the app writes for the two claims with
  no answer and the 277s that answer it (see `STATUS`); `recheck/` three coverage denials (see `RECHECK`), their 837
  and 835, and the list Check Eligibility Again writes for them. `problems/` holds an 835 that doesn't balance (kept out of `samples/` itself so
  opening the folder opens the payers' files).

## Rules that keep it working

- **Core stays free of Avalonia.**
- **The samples are pinned.** `ReaderTests` and `ChecksTests` say what each sample claim is and what the checks find:
  plant a new situation in `make_samples.py` and pin it together. The payers' samples balance; only `problems/` doesn't.
- **Words come from `Words`, `CodeList` and `RemitCodes`**, so the window, the reports and agents say the same thing.
  A code a list hasn't got is shown as not in the list, never guessed. Change `Codes/*.tsv` only by running
  `tools/make_codes.py`.
- **Every check has an id, a why and a source**, and a test says so.
- **Underpayments are below what the schedule expects, never wrong.** The schedule is the person's; every flag names
  the rows it rests on.
- **Drafts are drafts, and nothing is sent.** An appeal letter says it's a draft at the top and marks in [brackets]
  what only a person can add; a corrected claim is a list of changes, not an edited 837. Both are files the person
  saves.
- **The worklist's state is the person's record**, in remittance-work.json beside the 835s; tests that change it work
  on `Samples.Copy()`.
- **Days are counted to `Today`**, which the window and tests set (tests use 2026-11-24), never to the clock directly.
- **A window test that fails leaves its window open, and Avalonia's reset then fails with `fonts:SystemFonts`,** which
  hides the real failure: close windows in `finally`.
- **The samples' 276 is what the app writes.** `StatusTests` builds it from the samples' claims with no answer and
  compares it byte for byte with `status/riverbend-276-1124.x12`: change the builder and `make_samples.py` together.
- **The samples' recheck list is what the app writes, and AVA Eligibility reads it.** `RecheckTests` compares
  `EligibilityRecheck.Csv` with `recheck/eligibility-recheck.csv` byte for byte; AVA Eligibility keeps a copy in its
  `samples/denied/` and its `DeniedTests` read it. Change the columns in both apps, and `make_samples.py` in both.
- **Nothing is sent without the person.** Sending is off until they turn it on; Ask Now asks first, naming how many
  claims and where; the address must be HTTPS unless it's this computer. Tests send only to `MockClearinghouse` on
  127.0.0.1; never add a test that reaches a real clearinghouse. The password never goes in `settings.json`.
- **Waiting on the UI thread:** a window test that awaits work started on the UI thread uses `HeadlessApp.Wait`, which
  runs the UI thread's jobs while it waits; `.GetResult()` there deadlocks.
- **The no-leak test is the contract.** `AgentTests.No_tool_result_…` calls every reading tool on everything in the
  samples, writes every report and appeal draft, and fails if any answer or file holds a name, member ID, account,
  payer claim, line control, check, trace or bank account number, or a birth or service date from the samples
  (`Phi()`). A new tool goes into it; a new place people's details come from goes into `Masker` and `Phi()`.
- **Agents never send, and record only in the window.** `ask_clearinghouse` and `mark_work` run only in the open window
  (ask_clearinghouse through Ask Now's question); `write_status_request` and `write_eligibility_recheck` need values allowed; reports and appeal
  drafts are masked unless allowed.
- **New tools** need `[Description]` on the tool and every parameter (snake_case names), a place in
  `AgentTests.ToolNames`, a test, and a line in the README. Recipes are run call by call.
- **The icon** is drawn in `src/AVARemittance/Assets/Icon/AppIcon.svg` (and `AppIcon-small.svg` for 16 to 24 px);
  run `make-icons.sh` beside them after changing either and commit the `.ico`, `.png` and `.icns` it writes. Every
  window gets the icon from a style in `App.cs`, so new windows need nothing. On macOS the build (`build.yml`, on
  Linux) puts everything published in `AVARemittance.app/Contents/MacOS` with `packaging/macos/Info.plist` (its
  version follows `Directory.Build.props`'s); on Linux, `AVARemittance install-desktop` (`DesktopEntry.cs`, run by
  `Program` before any window) writes a desktop entry whose `StartupWMClass` is the window's X11 class, `AVARemittance`.
- **No real data in the repository.** Every person, payer, account, member ID, NPI, tax ID, bank account, check and
  trace number in the samples is invented.

## Making a change

- Run `dotnet test` after any change.
- Pushes to `main` publish builds to the rolling `latest` pre-release; a `v*` tag makes a proper release.
