# llamAmpere • Windows production plan

The [shared checklist](https://github.com/walladanger/Agent-Production-Tracker/blob/production-state/PRODUCTION-CHECKLIST.md) owns progress, identities, reviews and timestamps. This file describes the work for ec6e0ae and its Windows preview. Reconcile changed paths, candidate heads and dependencies before dispatch. Read [worker instructions](WORKER.md).

## LA-001 · Add headless launch validation

1. Check the current base revision and reserve `desktop-cli/LaunchOptions.cs` in the tracker.
2. Implement a dependency-free C# LaunchOptions record and parser for --server, --model, --gpus, --context, --port and --help. Reject missing values, duplicate switches, invalid GPU lists and out-of-range numbers. Preserve quoted paths. Test spaces, single/paired cards and bad ports.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-002 · Create the Atomic desktop theme

1. Check the current base revision and reserve `desktop/AtomicTheme.xaml` in the tracker.
2. Build a standalone WPF ResourceDictionary with keyed window, card, pill, badge and keyboard focus styles. Follow Atomic ink surfaces and one blue accent with restrained shadcn spacing and separators. Verify all resources resolve, contrast and high DPI.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-003 · Wire the CLI entry point

1. Check lead acceptance of LA-001 and reserve `desktop-cli/Program.cs`, `desktop-cli/llamAmpere.Cli.csproj` in the tracker.
2. Link the reviewed Engine and parser into a console application. Support start, Ctrl+C and health errors without opening WPF. Test help, nonzero exit on invalid input and owned-process cleanup.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-004 · Show live card and job telemetry

1. Check the current base revision and reserve `desktop/GpuSampler.cs`, `desktop/GpuPanel.cs` in the tracker.
2. Read nvidia-smi using invariant culture and bounded cancellation. Match jobs by UUID, label model, process ID, current task and last update. Render VRAM, GPU activity, watts, temperature and missing values. Test idle, stopped and stale workers.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-005 · Review the Windows desktop baseline

1. Check lead acceptance of LA-002, LA-004 and reserve `desktop/Engine.cs`, `desktop/MainWindow.cs`, `desktop/AmpereDesktop.csproj`, `common/peg-parser.h`, `desktop-tests` in the tracker.
2. Port the existing local preview, review the parser compatibility change, and wire the theme and GPU panel. Verify loopback-only operation, profile loading, file selectors and process ownership. Build Release and run argument regression tests.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-006 · Prepare application and terminal icons

1. Check the current base revision and reserve `desktop/Assets`, `desktop/Create-Desktop-Shortcut.ps1` in the tracker.
2. Create distinct original GUI and terminal icons in ICO format, including 16, 32, 48 and 256 px. Create two user desktop links, preserve unrelated shortcuts and ensure the CLI opens in a usable console. Inspect icon headers and link targets.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-007 · Validate independent model servers

1. Check lead acceptance of LA-005 and reserve `desktop/SessionPool.cs` in the tracker.
2. Reserve GPUs and ports atomically across three instances. Reject overlaps with paired mode, handle startup failures and release reservations when processes exit. Exercise collisions and independent shutdown using test doubles.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-008 · Build the model library

1. Check lead acceptance of LA-005 and reserve `desktop/ModelLibrary.cs` in the tracker.
2. Scan user-selected paths asynchronously, excluding projector and draft files from primary models. Group split GGUFs and report missing shards. Preserve original files and test cancellation, access errors and duplicate roots.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-009 · Expose supported inference controls

1. Check lead acceptance of LA-005 and reserve `desktop/RuntimeOptions.cs` in the tracker.
2. Inspect actual server help for supported cache, context, offload, preset, vision and draft options. Reject conflicts, estimate memory headroom and show the exact argument list without secrets. Test unsupported flags.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-010 · Complete the chat and log views

1. Check lead acceptance of LA-005 and reserve `desktop/ChatView.xaml`, `desktop/ChatView.xaml.cs` in the tracker.
2. Add streaming responses, stop, copy, model identity and local transcript export. Avoid recording prompts in diagnostic logs. Verify interrupted streams, empty replies and disconnects.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-011 · Restore the CUDA build

1. Check lead acceptance of LA-005 and reserve `scripts/windows-build.ps1` in the tracker.
2. Reproduce an x64 Release build with the supported compiler and SM86, record the exact revision and last failed target. Validate initialization separately per GPU and paired mode, without speed tests. Never pass off the CPU preview as CUDA.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-012 · Publish the repository landing page

1. Check the current base revision and reserve `README.md`, `docs/desktop`, `docs/media` in the tracker.
2. Separate upstream runtime claims from local preview status. Add a branded hero, an actual rendered screenshot, reproducible launch instructions and a source-linked historical benchmark chart. Check links and redact identifiers. Do not benchmark or upload results.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-013 · Package and verify Windows distribution

1. Check lead acceptance of LA-003, LA-006, LA-011 and reserve `desktop/Publish.ps1`, `desktop/Package.wxs`, `desktop/Bundle.wxs` in the tracker.
2. Package GUI, console, backend, legal notices and both icons. Generate hashes, verify ZIP contents and compare the embedded MSI. Verify install, upgrade, shortcuts and uninstall on a disposable Windows system while preserving models.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-014 · Finish desktop integration

1. Check lead acceptance of LA-007, LA-008, LA-009, LA-010 and reserve `desktop/MainWindow.cs`, `desktop/Engine.cs` in the tracker.
2. Connect session selection, validated launch settings, monitor, model search and chat with no placeholder actions. Verify accessibility, mixed DPI, keyboard flow and error handling. Capture actual final application states.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.

## LA-015 · Run release acceptance and handoff

1. Check lead acceptance of LA-013, LA-014, LA-012 and reserve `docs/RELEASE-CHECKLIST.md` in the tracker.
2. Check current candidate heads, CPU and CUDA correctness, both launch paths, model isolation, logs and known limitations. Collect reproducible evidence and update the user-facing release checklist. Leave merging and publication to the owner.
3. Record exact checks, observed results and limitations. Repair and review the diff again. Submit a focused PR and hand off the head and evidence to the lead before selecting more work.