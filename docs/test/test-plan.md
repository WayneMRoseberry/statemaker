# Test Plan: StateMaker — State Machine Builder Library & CLI

## 1. Scope

### What is Being Tested

| Component | Scope |
|-----------|-------|
| `State` | Variable storage, attribute storage, equality, hash codes, cloning |
| `Transition` | Record integrity, equality |
| `StateMachine` | State/transition management, starting state validation, IsValidMachine |
| `BuilderConfig` | Configuration parsing, valid/invalid combinations |
| `StateMachineBuilder` | Core BFS/DFS exploration, cycle detection, depth limits, state limits, null validation |
| `IRule` / `DeclarativeRule` | Condition evaluation, variable transformation, immutability |
| `RuleBuilder` | Fluent API correctness |
| `ExpressionEvaluator` | All operators, lenient/strict modes, error handling, sandboxing |
| `BuildDefinitionLoader` | JSON parsing, config extraction, error handling |
| `RuleFileLoader` | Declarative and custom rule loading, reflection, error handling |
| `FilterDefinitionLoader` | Filter JSON parsing, error handling |
| `FilterEngine` | Condition matching, attribute assignment, multi-rule merging |
| `PathFilter` | Forward/reverse BFS algorithm, path preservation, empty-result edge cases |
| `JsonExporter` | JSON serialization fidelity, attribute inclusion |
| `JsonImporter` | JSON deserialization fidelity, backward compatibility (missing attributes) |
| `DotExporter` | DOT syntax validity, starting state node, label content |
| `GraphMlExporter` | GraphML XML validity, yEd compatibility, starting-state color |
| `MermaidExporter` | Mermaid flowchart syntax, HTML escaping, starting-state node |
| `ExporterFactory` | Format string routing, unknown format error |
| `BuildCommand` | End-to-end build pipeline, output modes, format options |
| `ExportCommand` | Load + re-export pipeline, optional filter integration |
| `FilterCommand` | Filter + path traversal pipeline, `--list` mode |
| `HelpPrinter` | Help text completeness |
| `Program` / CLI entry point | Argument parsing, exit codes, error output |
| Test battery / oracle system | `TestBatteryExecutor`, `TestCaseGenerator`, `GenbuildVerification` |
| Sample data files | Round-trip correctness for all 37 sample files |

### What is NOT Being Tested (with justification)

| Excluded Area | Justification |
|---------------|---------------|
| GUI / interactive mode | Explicitly out of scope per all PRDs |
| YAML/XML file formats | JSON-only per PRD non-goals |
| SCXML / Petri net export | Advanced formats excluded per PRD non-goals |
| Parallel rule application | Sequential-only per PRD non-goals |
| Backward reachability filtering | Excluded per prd-state-filtering.md §5 |
| State machine execution/simulation | Builder generates; does not execute |
| `--quiet` flag, `--log-level` flag | Open questions in prd-console-application.md, not implemented |
| NuGet package publishing | Infrastructure concern, not library behavior |
| External assembly reflection failures on signed assemblies | Environment-specific, out of scope |

---

## 2. Requirements Mapping

Requirements are derived from the following PRD documents:

- **prd-state-machine-builder.md** → prefix `REQ-SMB`
- **prd-console-application.md** → prefix `REQ-CON`
- **prd-state-filtering.md** → prefix `REQ-FLT`
- **prd-expression-evaluation.md** → prefix `REQ-EXP`

### Core Data Structures (REQ-SMB-001 to REQ-SMB-006)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-SMB-001 | `State` stores variables as key-value pairs |
| REQ-SMB-002 | `State` supports programmatic construction |
| REQ-SMB-003 | `State` implements equality by variable+attribute content |
| REQ-SMB-004 | `IRule` interface: `IsAvailable`, `Execute`, `GetName` |
| REQ-SMB-005 | `StateMachine`: states dict, starting state, transitions list, add/remove |
| REQ-SMB-006 | `BuilderConfig` configuration class |

### State Machine Builder (REQ-SMB-007 to REQ-SMB-017)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-SMB-007 | `StateMachineBuilder` implements `IStateMachineBuilder` |
| REQ-SMB-008 | `Build(initialState, rules, config)` requires all three parameters |
| REQ-SMB-009 | Builder iterates rules from initial state |
| REQ-SMB-010 | Builder checks each new state for existing equivalents |
| REQ-SMB-011 | Equivalent state → transition to existing; stop that path (cycle prevention) |
| REQ-SMB-012 | New state → add to machine and continue exploration |
| REQ-SMB-013 | Respect `MaxDepth` if set |
| REQ-SMB-014 | Respect `MaxStates` if set |
| REQ-SMB-015 | Stop exploration when limit reached |
| REQ-SMB-016 | Null limits → exhaustive exploration |
| REQ-SMB-017 | Assign unique IDs to each state |

### Configuration Validation (REQ-SMB-018 to REQ-SMB-024)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-SMB-018 | Null initial state → `ArgumentNullException` |
| REQ-SMB-019 | Error message: "No initial state provided" |
| REQ-SMB-020 | Validate config before exploration |
| REQ-SMB-021 | Valid: exhaustive (both null), state-limited (MaxStates set), dual-limited |
| REQ-SMB-022 | Invalid: depth-only mode (MaxDepth set, MaxStates null) |
| REQ-SMB-023 | `InvalidOperationException` with descriptive message on invalid config |
| REQ-SMB-024 | Error message clearly identifies which rule was violated |

### Export/Import (REQ-SMB-025 to REQ-SMB-031)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-SMB-025 | JSON export |
| REQ-SMB-026 | GraphML export |
| REQ-SMB-027 | DOT export |
| REQ-SMB-028 | Each format includes all states, transitions, rule names |
| REQ-SMB-029 | JSON import |
| REQ-SMB-030 | Import preserves states, transitions, IDs, rule names |
| REQ-SMB-031 | Imported machine is re-exportable without information loss |

### Declarative Rules (REQ-SMB-035 to REQ-SMB-051)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-SMB-035 | Declarative rule mechanism (no C# coding required) |
| REQ-SMB-036 | DeclarativeRule has name, condition, transformations |
| REQ-SMB-037 | `DefineRule(name, condition, transformations)` API |
| REQ-SMB-038 | Boolean condition expressions (==, !=, <, >, <=, >=, &&, \|\|, !) |
| REQ-SMB-039 | Transformation expressions: literals, variable references, arithmetic |
| REQ-SMB-040 | File loader reads JSON definition files |
| REQ-SMB-041 | JSON supports optional `initialState` object |
| REQ-SMB-042 | File loader returns `State` from `initialState` if present |
| REQ-SMB-043 | Developer provides state programmatically when absent |
| REQ-SMB-044 | JSON file format only |
| REQ-SMB-045 | File loader validates and provides clear error messages |
| REQ-SMB-046 | Declarative rules implement `IRule` |
| REQ-SMB-047 | Variable references are case-sensitive |
| REQ-SMB-048 | Mixed declarative + custom rules in same build |
| REQ-SMB-049 | JSON supports custom rules via `type: "custom"`, `className`, `assembly` |
| REQ-SMB-050 | Custom rules instantiated via reflection (parameterless constructor) |
| REQ-SMB-051 | Invalid `IRule` implementation → clear loader error |

### Custom Rule Implementation (REQ-SMB-052 to REQ-SMB-056)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-SMB-052 | `Execute` must not modify input state |
| REQ-SMB-053 | `Execute` returns new `State`; original unchanged |
| REQ-SMB-054 | Custom rules implementable in external assemblies |
| REQ-SMB-055 | External assembly rules work identically to in-project rules |
| REQ-SMB-056 | Custom rules loadable from NuGet / DLLs |

### Logging (REQ-SMB-057 to REQ-SMB-061)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-SMB-057 | Three severity levels: INFO, DEBUG, ERROR |
| REQ-SMB-058 | Default level: INFO + ERROR (DEBUG off) |
| REQ-SMB-059 | Extensible logger interface |
| REQ-SMB-060 | Default logger outputs to console |
| REQ-SMB-061 | State variables: primitives only (string, int, bool, float) |

### Console Application (REQ-CON-001 to REQ-CON-020)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-CON-001 | No-args → print help |
| REQ-CON-002 | Help includes usage syntax, command descriptions, examples |
| REQ-CON-003 | `build <file>` command accepted |
| REQ-CON-004 | Build definition file: initialState + rules + config sections |
| REQ-CON-005 | `--output` / `-o` specifies output file |
| REQ-CON-006 | `--format` / `-f` specifies export format; default `json` |
| REQ-CON-007 | Omitted `--output` → stdout |
| REQ-CON-008 | `export <file>` command accepted |
| REQ-CON-009 | `export --format` specifies target format |
| REQ-CON-010 | `export --output` specifies output file |
| REQ-CON-011 | Omitted `--output` on export → stdout |
| REQ-CON-012 | Export uses `JsonImporter` to load, then appropriate exporter |
| REQ-CON-013 | Build definition: single JSON with `initialState`, `rules`, `config` |
| REQ-CON-014 | `initialState` is name/value object |
| REQ-CON-015 | `rules` matches `RuleFileLoader` format |
| REQ-CON-016 | `config` is optional; defaults used if omitted |
| REQ-CON-017 | Errors → message + full stack trace to stderr |
| REQ-CON-018 | Errors → non-zero exit code |
| REQ-CON-019 | Success → exit code 0 |
| REQ-CON-020 | `filter` command available: `filter <sm-file> <filter-file> [options]` |

### State Filtering (REQ-FLT-001 to REQ-FLT-027)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-FLT-001 | Filter definitions in JSON file format |
| REQ-FLT-002 | Each filter rule has a `condition` field (NCalc expression) |
| REQ-FLT-003 | Conditions evaluated against state variables |
| REQ-FLT-004 | State matching any filter rule → "selected" |
| REQ-FLT-005 | Multiple filter rules per file, each with own condition + attributes |
| REQ-FLT-006 | Condition can reference `_stateId` |
| REQ-FLT-007 | `State` has separate `Attributes` dictionary from `Variables` |
| REQ-FLT-008 | Filter rules specify attribute key-value pairs for matching states |
| REQ-FLT-009 | Attribute values support string, number, boolean, null |
| REQ-FLT-010 | Attributes do not interfere with variables or rule evaluation |
| REQ-FLT-011 | Attributes preserved through export |
| REQ-FLT-012 | Filter engine accepts `StateMachine` + definition, returns selected states |
| REQ-FLT-013 | Conditions evaluated using existing `IExpressionEvaluator` |
| REQ-FLT-014 | Matching states get specified attributes added |
| REQ-FLT-015 | Multi-rule match → attributes merged (later rules overwrite duplicate keys) |
| REQ-FLT-016 | Path traversal: produce machine with only states on paths to selected states |
| REQ-FLT-017 | Filtered machine includes all transitions between retained states |
| REQ-FLT-018 | Starting state always included if any path exists |
| REQ-FLT-019 | Non-path states excluded |
| REQ-FLT-020 | No matching states → empty machine |
| REQ-FLT-021 | `filter` command: `filter <sm-file> <filter-file> [options]` |
| REQ-FLT-022 | `filter` command: `--format` and `--output` options |
| REQ-FLT-023 | `export --filter <file>` option applies filter before exporting |
| REQ-FLT-024 | Filter applied before export when `--filter` present |
| REQ-FLT-025 | Output formats: json, dot, graphml, mermaid |
| REQ-FLT-026 | `filter --list` outputs JSON array of full matching state definitions |
| REQ-FLT-027 | Attributes rendered in export output (visually distinguished from variables) |

### Expression Evaluation (REQ-EXP-001 to REQ-EXP-010)

| Req ID | Requirement Summary |
|--------|---------------------|
| REQ-EXP-001 | `IExpressionEvaluator` interface: `EvaluateBoolean`, `Evaluate` |
| REQ-EXP-002 | NCalcSync v5.11.0 implementation |
| REQ-EXP-003 | Comparison operators: ==, !=, <, >, <=, >= |
| REQ-EXP-004 | Logical operators: &&, \|\|, ! |
| REQ-EXP-005 | Literal values: strings (single-quoted), integers, booleans, floats |
| REQ-EXP-006 | Variable resolution: case-sensitive exact match |
| REQ-EXP-007 | Arithmetic: +, -, *, / and parentheses |
| REQ-EXP-008 | Error handling: undefined variable, type mismatch, division by zero, invalid syntax |
| REQ-EXP-009 | Sandboxing: no file/network/reflection/arbitrary code access |
| REQ-EXP-010 | Lenient mode: treats undefined variables as null instead of throwing |

---

## 3. Test Strategy

### 3.1 Testing Levels

| Level | Scope | Target Files |
|-------|-------|-------------|
| **Unit** | Individual classes in isolation, all dependencies mocked or controlled | `StateTests`, `TransitionTests`, `StateMachineTests`, `BuilderConfigTests`, `ExpressionEvaluatorTests`, `DeclarativeRuleTests`, `RuleBuilderTests`, `LoggerTests`, `ExporterTests`, `ExporterFactoryTests`, `HelpPrinterTests` |
| **Integration** | Multi-class interactions; real file I/O with temp files; real JSON parsing | `StateMachineBuilderTests`, `StateMachineShapeTests`, `RuleFileLoaderTests`, `BuildDefinitionLoaderTests`, `FilterDefinitionLoaderTests`, `FilterEngineTests`, `PathFilterTests`, `GenbuildVerificationTests` |
| **System / End-to-End** | Full CLI pipeline; program entry point to file output | `EndToEndTests`, `ProgramTests`, `BuildCommandTests`, `ExportCommandTests`, `FilterCommandTests` |
| **Oracle / Regression** | Machine-generated expected output compared against builder output | `TestBatteryTests`, `GenbuildVerificationTests`, sample data round-trip tests |

### 3.2 Tools and Frameworks

| Purpose | Tool |
|---------|------|
| Test framework | xUnit 2.4.2 |
| Coverage collection | coverlet.collector 3.2.0 |
| Coverage reporting | `dotnet test --collect:"XPlat Code Coverage"` + ReportGenerator |
| Test runner | `dotnet test` / Visual Studio Test Explorer |
| Mock framework | No external mock library present; test doubles via in-project fake implementations |
| Assertion library | xUnit built-in `Assert` class |
| Parameterized tests | xUnit `[Theory]` + `[InlineData]` / `[MemberData]` |
| Performance baseline | Manual timing in integration tests; no dedicated load framework needed for v0.x |
| Static analysis | .NET Analyzers (enabled via `Directory.Build.props`) |

### 3.3 Environment Requirements

1. .NET 6.0 SDK installed and on PATH
2. Solution builds without warnings (`TreatWarningsAsErrors = true`)
3. All NuGet packages restored (NCalcSync 5.11.0, xUnit 2.4.2, coverlet 3.2.0)
4. Sample data files copied to test output directory (configured in `StateMaker.Tests.csproj`)
5. Write permission to temp directory for file-based tests
6. No external services required (no database, no network calls)
7. `dotnet test` succeeds on a clean checkout

Run command:
```bash
dotnet test src/StateMaker.Tests/StateMaker.Tests.csproj \
  --collect:"XPlat Code Coverage" \
  --results-directory ./reports/coverage \
  -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include="[StateMaker]*" \
  -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.ExcludeByAttribute="GeneratedCodeAttribute"
```

### 3.4 Test Data Strategy

| Category | Approach |
|----------|----------|
| State variables | Inline construction via `new State()` with explicit key-value pairs |
| Rule definitions | Inline `RuleBuilder.DefineRule(...)` or hand-authored JSON strings |
| JSON file tests | `File.WriteAllText` to `Path.GetTempFileName()` in test setup; deleted in teardown (or use `[IDisposable]` fixtures) |
| Sample data files | Version-controlled in `src/StateMaker.Tests/sampledata/`; loaded via relative paths |
| Expected machine shapes | `ReverseRuleGenerator` produces oracle machines for shape verification |
| Boundary values | Explicit inline `[InlineData]` cases for depth=0, depth=1, MaxStates=1, single-rule machines |

**No hardcoded magic strings for variable names or values in test helpers.** All test data is either constructed from named constants or is self-documenting inline data.

### 3.5 Mocking Strategy

**What to mock / stub:**
- `IStateMachineLogger` — use `NullLogger` stub or capture-log fake for verifying log output
- `IExpressionEvaluator` — stub in `DeclarativeRule` unit tests to isolate rule logic from evaluator
- `TextWriter` (stdout/stderr) — use `StringWriter` for CLI command tests (already done in existing tests)

**What never to mock:**
- `State`, `StateMachine`, `Transition` — real instances only
- `ExpressionEvaluator` in integration tests — use real NCalc evaluation
- File I/O in integration tests — use real temp files

### 3.6 Naming Conventions

```
[ClassName]_[MethodOrScenario]_[ExpectedOutcome]
```

Examples:
- `StateMachineBuilder_Build_NullInitialState_ThrowsArgumentNullException`
- `ExpressionEvaluator_EvaluateBoolean_UndefinedVariable_LenientReturnsNull`
- `PathFilter_Filter_NoMatchingStates_ReturnsEmptyMachine`

---

## 4. Risk Assessment

| Risk ID | Risk | Likelihood | Impact | Priority | Mitigation |
|---------|------|-----------|--------|----------|-----------|
| RISK-001 | State equality contract broken by hashcode collision | Low | Critical | P0 | Explicit hash-collision tests; sorted-key hash algorithm |
| RISK-002 | BFS/DFS exploration produces different state machine shapes (non-determinism) | Medium | High | P0 | Equivalence tests per `prd-exploration-strategy-equivalence-tests.md` |
| RISK-003 | Cycle detection misses equivalent states when variable order differs | Low | Critical | P0 | Dictionary-order-independent equality tests in `StateTests` |
| RISK-004 | `DeclarativeRule.Execute` mutates input state (violates REQ-SMB-052/053) | Low | High | P1 | Immutability tests: assert original state unchanged after Execute |
| RISK-005 | NCalc sandboxing bypass via injected expressions | Low | High | P1 | Security expression tests (file paths, `System.IO`, reflection calls) |
| RISK-006 | PathFilter forward/reverse BFS drops valid paths at graph branch points | Medium | High | P1 | Parameterized shape tests: 2-branch, merge, loopback topologies |
| RISK-007 | JSON importer backward-compat break when `attributes` field absent | Medium | Medium | P1 | Load legacy machine files without `attributes`; assert empty dict |
| RISK-008 | MaxStates limit causes non-deterministic state selection based on rule order | Medium | Medium | P2 | Document and test that rule order affects boundary behavior |
| RISK-009 | Duplicate transitions created by multiple rules generating same state pair | Medium | Low | P2 | Transition deduplication tests |
| RISK-010 | CLI exit codes incorrect on partial success | Low | High | P1 | Exit code verification in `ProgramTests` and `EndToEndTests` |
| RISK-011 | GraphML/DOT output fails to parse in target tools (yEd, Graphviz) | Medium | Medium | P2 | Schema validation tests; known-good sample round-trips |
| RISK-012 | Custom rule reflection fails with misleading error on wrong assembly | Low | Medium | P2 | Loader error message quality tests |
| RISK-013 | FilterEngine attribute merge order not deterministic | Low | Medium | P2 | Multi-rule filter tests asserting last-rule-wins behavior |
| RISK-014 | Expression case-sensitivity not enforced (REQ-SMB-047 / REQ-EXP-006) | Low | High | P1 | Case-sensitivity tests for all variable references |

---

## 5. Entry / Exit Criteria

### Entry Criteria

- [ ] All source files compile without errors or warnings (`TreatWarningsAsErrors = true`)
- [ ] NuGet packages restored
- [ ] Sample data files present in `sampledata/` directory
- [ ] Test project builds successfully
- [ ] At least one test passes (smoke check)

### Exit Criteria

- [ ] All P0 and P1 tests pass with no failures
- [ ] Line coverage ≥ 95% (hard minimum)
- [ ] Branch coverage ≥ 90% (hard minimum)
- [ ] Zero open defects at Critical or High severity
- [ ] Traceability matrix complete (no orphan requirements, no orphan tests)
- [ ] All sample data round-trip tests pass
- [ ] No skipped tests without documented justification
- [ ] Static analysis passes (no analyzer warnings treated as errors)

---

## 6. Schedule & Resources

### Resources

| Role | Responsibility |
|------|---------------|
| Developer / Test Author | Write and maintain all unit and integration tests |
| Code Reviewer | Review test coverage for new PRs |

### Dependencies

- All test work is self-contained; no external services, no CI secrets required
- New features require test authoring before merge (TDD)
- Sample data files are version-controlled and must be updated when machine topology changes

---

## 7. Traceability Matrix

> **Status key:** `Covered` = test exists and passes | `Partial` = some cases covered | `Gap` = no test exists

| Req ID | Requirement Summary | Test Class(es) | Test Method Pattern | Type | Priority | Status |
|--------|---------------------|----------------|---------------------|------|----------|--------|
| REQ-SMB-001 | State stores variables | `StateTests` | `State_Variables_*` | Unit | P0 | Covered |
| REQ-SMB-002 | State programmatic construction | `StateTests` | `State_Constructor_*` | Unit | P0 | Covered |
| REQ-SMB-003 | State equality by content | `StateTests` | `State_Equality_*` | Unit | P0 | Covered |
| REQ-SMB-004 | IRule interface methods | `DeclarativeRuleTests`, `RuleBuilderTests` | `Rule_IsAvailable_*`, `Rule_Execute_*`, `Rule_GetName_*` | Unit | P0 | Covered |
| REQ-SMB-005 | StateMachine properties and methods | `StateMachineTests` | `StateMachine_*` | Unit | P0 | Covered |
| REQ-SMB-006 | BuilderConfig class | `BuilderConfigTests` | `BuilderConfig_*` | Unit | P0 | Covered |
| REQ-SMB-007 | StateMachineBuilder implements interface | `StateMachineBuilderTests` | `Builder_ImplementsInterface` | Unit | P0 | Covered |
| REQ-SMB-008 | Build requires all three params | `StateMachineBuilderTests` | `Build_NullRules_Throws`, `Build_NullConfig_Throws` | Unit | P0 | Covered |
| REQ-SMB-009 | Builder iterates rules | `StateMachineBuilderTests` | `Build_AppliesAllAvailableRules_*` | Integration | P0 | Covered |
| REQ-SMB-010 | New state existence check | `StateMachineBuilderTests` | `Build_DetectsEquivalentState_*` | Integration | P0 | Covered |
| REQ-SMB-011 | Cycle prevention (existing state → transition only) | `StateMachineBuilderTests`, `StateMachineShapeTests` | `Build_LoopbackCreatesTransition_*` | Integration | P0 | Covered |
| REQ-SMB-012 | New state added and explored | `StateMachineBuilderTests` | `Build_NewState_AddedToMachine` | Integration | P0 | Covered |
| REQ-SMB-013 | MaxDepth respected | `StateMachineBuilderTests` | `Build_MaxDepth_*` | Integration | P0 | Covered |
| REQ-SMB-014 | MaxStates respected | `StateMachineBuilderTests` | `Build_MaxStates_*` | Integration | P0 | Covered |
| REQ-SMB-015 | Exploration stops at limit | `StateMachineBuilderTests` | `Build_StopsAtLimit_*` | Integration | P0 | Covered |
| REQ-SMB-016 | Null limits → exhaustive | `StateMachineBuilderTests` | `Build_ExhaustiveMode_*` | Integration | P0 | Covered |
| REQ-SMB-017 | Unique state IDs | `StateMachineBuilderTests` | `Build_AssignsUniqueIds` | Unit | P0 | Covered |
| REQ-SMB-018 | Null initial state → ArgumentNullException | `StateMachineBuilderTests` | `Build_NullInitialState_ThrowsArgumentNullException` | Unit | P0 | Covered |
| REQ-SMB-019 | Error message "No initial state provided" | `StateMachineBuilderTests` | `Build_NullInitialState_MessageContainsExpectedText` | Unit | P0 | Covered |
| REQ-SMB-020 | Config validated before exploration | `StateMachineBuilderTests` | `Build_InvalidConfig_ThrowsBeforeExploration` | Unit | P0 | Covered |
| REQ-SMB-021 | Valid config combinations | `BuilderConfigTests` | `Config_Valid_*` | Unit | P0 | Covered |
| REQ-SMB-022 | Invalid: depth-only (no MaxStates) | `StateMachineBuilderTests` | `Build_DepthOnlyConfig_ThrowsInvalidOperation` | Unit | P0 | Covered |
| REQ-SMB-023 | InvalidOperationException on invalid config | `StateMachineBuilderTests` | `Build_InvalidConfig_ThrowsInvalidOperationException` | Unit | P0 | Covered |
| REQ-SMB-024 | Error message identifies violated rule | `StateMachineBuilderTests` | `Build_InvalidConfig_MessageDescribesViolation` | Unit | P1 | Partial |
| REQ-SMB-025 | JSON export | `ExporterTests` | `JsonExporter_*` | Unit | P0 | Covered |
| REQ-SMB-026 | GraphML export | `ExporterTests` | `GraphMlExporter_*` | Unit | P0 | Covered |
| REQ-SMB-027 | DOT export | `ExporterTests` | `DotExporter_*` | Unit | P0 | Covered |
| REQ-SMB-028 | All formats include states/transitions/rules | `ExporterTests` | `*Exporter_IncludesAllTransitions` | Unit | P0 | Covered |
| REQ-SMB-029 | JSON import | `EndToEndTests` | `Import_JsonFile_*` | Integration | P0 | Covered |
| REQ-SMB-030 | Import preserves full structure | `EndToEndTests` | `Import_PreservesStateIds_*` | Integration | P0 | Covered |
| REQ-SMB-031 | Imported machine re-exportable | `EndToEndTests` | `Import_ThenExport_*` | Integration | P0 | Covered |
| REQ-SMB-035 | Declarative rule mechanism | `DeclarativeRuleTests` | `DeclarativeRule_*` | Unit | P0 | Covered |
| REQ-SMB-036 | DeclarativeRule: name, condition, transformations | `DeclarativeRuleTests` | `DeclarativeRule_Properties_*` | Unit | P0 | Covered |
| REQ-SMB-037 | DefineRule API | `RuleBuilderTests` | `RuleBuilder_DefineRule_*` | Unit | P0 | Covered |
| REQ-SMB-038 | Boolean condition operators | `ExpressionEvaluatorTests` | `EvaluateBoolean_*Operator_*` | Unit | P0 | Covered |
| REQ-SMB-039 | Transformation expressions | `DeclarativeRuleTests` | `Execute_Transformation_*` | Unit | P0 | Covered |
| REQ-SMB-040 | File loader reads JSON | `RuleFileLoaderTests` | `LoadFromJson_*` | Integration | P0 | Covered |
| REQ-SMB-041 | JSON supports optional initialState | `BuildDefinitionLoaderTests` | `Load_WithInitialState_*` | Integration | P0 | Covered |
| REQ-SMB-042 | File loader returns State from initialState | `BuildDefinitionLoaderTests` | `Load_InitialState_ReturnsStateObject` | Integration | P0 | Covered |
| REQ-SMB-043 | Developer provides state if absent | `BuildDefinitionLoaderTests` | `Load_NoInitialState_ReturnsNullState` | Integration | P0 | Covered |
| REQ-SMB-044 | JSON file format only | N/A — non-goal test; no loader for non-JSON | — | — | N/A |
| REQ-SMB-045 | File loader validates with clear errors | `RuleFileLoaderTests`, `BuildDefinitionLoaderTests` | `Load_InvalidJson_ThrowsJsonParseException` | Integration | P1 | Covered |
| REQ-SMB-046 | Declarative rules implement IRule | `DeclarativeRuleTests` | `DeclarativeRule_ImplementsIRule` | Unit | P0 | Covered |
| REQ-SMB-047 | Variable references case-sensitive | `ExpressionEvaluatorTests`, `DeclarativeRuleTests` | `*_CaseSensitiveVariableName_*` | Unit | P1 | Covered |
| REQ-SMB-048 | Mixed declarative + custom rules | `StateMachineBuilderTests` | `Build_MixedRules_*` | Integration | P1 | Covered |
| REQ-SMB-049 | JSON custom rule entry | `RuleFileLoaderTests` | `Load_CustomRuleType_*` | Integration | P1 | Covered |
| REQ-SMB-050 | Custom rules via reflection | `RuleFileLoaderTests` | `Load_CustomRule_InstantiatesViaReflection` | Integration | P1 | Covered |
| REQ-SMB-051 | Non-IRule class → clear error | `RuleFileLoaderTests` | `Load_CustomRule_InvalidClass_ThrowsClearError` | Integration | P1 | Partial |
| REQ-SMB-052 | Execute must not modify input state | `DeclarativeRuleTests` | `Execute_DoesNotMutateInputState` | Unit | P0 | Covered |
| REQ-SMB-053 | Execute returns new State | `DeclarativeRuleTests` | `Execute_ReturnsNewStateObject` | Unit | P0 | Covered |
| REQ-SMB-057 | Three log severity levels | `LoggerTests` | `Logger_LogInfo_*`, `Logger_LogDebug_*`, `Logger_LogError_*` | Unit | P2 | Covered |
| REQ-SMB-058 | Default: INFO + ERROR | `LoggerTests` | `Logger_DefaultLevel_*` | Unit | P2 | Covered |
| REQ-SMB-059 | Extensible logger interface | `LoggerTests` | `Logger_CustomImplementation_*` | Unit | P2 | Covered |
| REQ-CON-001 | No-args → print help | `ProgramTests` | `Program_NoArgs_PrintsHelp` | System | P1 | Covered |
| REQ-CON-002 | Help content completeness | `HelpPrinterTests` | `HelpPrinter_ContainsUsage_*` | Unit | P2 | Covered |
| REQ-CON-003 | `build` command accepted | `ProgramTests`, `BuildCommandTests` | `Program_BuildCommand_*` | System | P0 | Covered |
| REQ-CON-004 | Build definition file format | `BuildCommandTests` | `BuildCommand_ValidDefinition_*` | Integration | P0 | Covered |
| REQ-CON-005 | `--output` / `-o` accepted | `BuildCommandTests` | `BuildCommand_OutputFlag_*` | Integration | P1 | Covered |
| REQ-CON-006 | `--format` / `-f` accepted; default json | `BuildCommandTests` | `BuildCommand_FormatFlag_*`, `BuildCommand_DefaultFormat_*` | Integration | P1 | Covered |
| REQ-CON-007 | No output → stdout | `BuildCommandTests` | `BuildCommand_NoOutput_WritesToStdout` | Integration | P1 | Covered |
| REQ-CON-008 | `export` command accepted | `ExportCommandTests` | `ExportCommand_*` | Integration | P0 | Covered |
| REQ-CON-009 | export --format | `ExportCommandTests` | `ExportCommand_Format_*` | Integration | P1 | Covered |
| REQ-CON-010 | export --output | `ExportCommandTests` | `ExportCommand_Output_*` | Integration | P1 | Covered |
| REQ-CON-011 | Export no output → stdout | `ExportCommandTests` | `ExportCommand_NoOutput_WritesToStdout` | Integration | P1 | Covered |
| REQ-CON-012 | Export uses JsonImporter | `ExportCommandTests` | `ExportCommand_UsesJsonImporter` | Integration | P1 | Covered |
| REQ-CON-016 | Config section optional | `BuildCommandTests` | `BuildCommand_NoConfig_UsesDefaults` | Integration | P1 | Covered |
| REQ-CON-017 | Errors → stderr with stack trace | `ProgramTests` | `Program_Error_WritesToStderr_WithStackTrace` | System | P1 | Covered |
| REQ-CON-018 | Error → non-zero exit code | `ProgramTests` | `Program_Error_ReturnsNonZeroExitCode` | System | P0 | Covered |
| REQ-CON-019 | Success → exit code 0 | `ProgramTests` | `Program_Success_ReturnsZeroExitCode` | System | P0 | Covered |
| REQ-CON-020 | `filter` command | `FilterCommandTests` | `FilterCommand_*` | System | P1 | Covered |
| REQ-FLT-001 | Filter JSON format | `FilterDefinitionLoaderTests` | `Load_ValidFilterJson_*` | Integration | P1 | Covered |
| REQ-FLT-002 | Filter condition field | `FilterDefinitionLoaderTests` | `Load_FilterCondition_*` | Integration | P1 | Covered |
| REQ-FLT-003 | Conditions against state variables | `FilterEngineTests` | `FilterEngine_ConditionMatchesVariables_*` | Integration | P0 | Covered |
| REQ-FLT-004 | Any matching filter → selected | `FilterEngineTests` | `FilterEngine_AnyRuleMatch_SelectsState` | Integration | P0 | Covered |
| REQ-FLT-005 | Multiple filter rules | `FilterEngineTests` | `FilterEngine_MultipleRules_*` | Integration | P1 | Covered |
| REQ-FLT-006 | `_stateId` in condition | `FilterEngineTests` | `FilterEngine_StateIdCondition_*` | Integration | P1 | Covered |
| REQ-FLT-007 | State.Attributes separate from Variables | `StateTests` | `State_Attributes_SeparateFromVariables` | Unit | P0 | Covered |
| REQ-FLT-008 | Filter assigns attributes | `FilterEngineTests` | `FilterEngine_AssignsAttributes_*` | Integration | P0 | Covered |
| REQ-FLT-009 | Attribute value types | `FilterEngineTests` | `FilterEngine_AttributeTypes_*` | Integration | P1 | Covered |
| REQ-FLT-010 | Attributes don't interfere with rules | `FilterEngineTests` | `FilterEngine_AttributesDoNotAffectRuleEval` | Integration | P1 | Covered |
| REQ-FLT-011 | Attributes preserved in export | `ExporterTests` | `*Exporter_PreservesAttributes` | Unit | P1 | Covered |
| REQ-FLT-012 | Filter engine API | `FilterEngineTests` | `FilterEngine_Apply_*` | Integration | P0 | Covered |
| REQ-FLT-013 | Uses IExpressionEvaluator | `FilterEngineTests` | `FilterEngine_UsesExpressionEvaluator` | Unit | P1 | Covered |
| REQ-FLT-014 | Matching states get attributes | `FilterEngineTests` | `FilterEngine_MatchingState_GetsAttributes` | Integration | P0 | Covered |
| REQ-FLT-015 | Multi-rule attribute merge (last wins) | `FilterEngineTests` | `FilterEngine_MultiRuleMatch_LastRuleWins` | Integration | P1 | Partial |
| REQ-FLT-016 | Path traversal: only states on paths | `PathFilterTests` | `PathFilter_RetainsOnlyPathStates_*` | Integration | P0 | Covered |
| REQ-FLT-017 | Filtered machine includes path transitions | `PathFilterTests` | `PathFilter_RetainsTransitions_*` | Integration | P0 | Covered |
| REQ-FLT-018 | Starting state always included | `PathFilterTests` | `PathFilter_AlwaysIncludesStartingState` | Integration | P0 | Covered |
| REQ-FLT-019 | Non-path states excluded | `PathFilterTests` | `PathFilter_ExcludesNonPathStates_*` | Integration | P0 | Covered |
| REQ-FLT-020 | No matches → empty machine | `PathFilterTests` | `PathFilter_NoMatches_ReturnsEmptyMachine` | Integration | P0 | Covered |
| REQ-FLT-021 | filter command syntax | `FilterCommandTests` | `FilterCommand_Syntax_*` | System | P1 | Covered |
| REQ-FLT-022 | filter --format, --output | `FilterCommandTests` | `FilterCommand_FormatOption_*` | System | P1 | Covered |
| REQ-FLT-023 | export --filter option | `ExportCommandTests` | `ExportCommand_WithFilterOption_*` | System | P1 | Covered |
| REQ-FLT-024 | Filter applied before export | `ExportCommandTests` | `ExportCommand_FilterAppliedBeforeExport` | Integration | P1 | Covered |
| REQ-FLT-025 | All 4 output formats (incl. mermaid) | `FilterCommandTests` | `FilterCommand_MermaidFormat_*` | System | P1 | Covered |
| REQ-FLT-026 | filter --list outputs state JSON | `FilterCommandTests` | `FilterCommand_ListFlag_*` | System | P1 | Covered |
| REQ-FLT-027 | Attributes in export output | `ExporterTests` | `*Exporter_AttributesDistinguishedFromVariables` | Unit | P2 | Partial |
| REQ-EXP-001 | IExpressionEvaluator interface | `ExpressionEvaluatorTests` | `Evaluator_ImplementsInterface` | Unit | P0 | Covered |
| REQ-EXP-003 | Comparison operators | `ExpressionEvaluatorTests` | `EvaluateBoolean_Comparison_*` | Unit | P0 | Covered |
| REQ-EXP-004 | Logical operators | `ExpressionEvaluatorTests` | `EvaluateBoolean_Logical_*` | Unit | P0 | Covered |
| REQ-EXP-005 | Literal values | `ExpressionEvaluatorTests` | `EvaluateBoolean_Literals_*` | Unit | P0 | Covered |
| REQ-EXP-006 | Case-sensitive variable resolution | `ExpressionEvaluatorTests` | `Evaluate_CaseSensitive_*` | Unit | P1 | Covered |
| REQ-EXP-007 | Arithmetic operators | `ExpressionEvaluatorTests` | `Evaluate_Arithmetic_*` | Unit | P0 | Covered |
| REQ-EXP-008 | Error handling (undefined, division by zero, syntax) | `ExpressionEvaluatorTests` | `Evaluate_Error_*` | Unit | P0 | Covered |
| REQ-EXP-009 | Sandboxing (no system access) | `ExpressionEvaluatorTests` | `Evaluate_Sandbox_*` | Unit | P1 | Gap |
| REQ-EXP-010 | Lenient mode: undefined → null | `ExpressionEvaluatorTests` | `EvaluateLenient_UndefinedVariable_ReturnsNull` | Unit | P1 | Covered |

---

## 8. Identified Gaps and New Tests Required

The following test cases are missing or incomplete and must be authored:

### GAP-001 — REQ-SMB-024: Config error message quality (Partial)
**Test class:** `StateMachineBuilderTests`
**Tests needed:**
- `Build_DepthOnlyConfig_ErrorMessageMentionsMaxStates` — assert message contains "MaxStates" or equivalent language
- `Build_DepthOnlyConfig_ErrorMessageMentionsDepthOnly` — assert message describes depth-only as the specific violation

### GAP-002 — REQ-SMB-051: Non-IRule class loading error (Partial)
**Test class:** `RuleFileLoaderTests`
**Tests needed:**
- `Load_CustomRule_ClassNotImplementingIRule_ThrowsDescriptiveError` — register a real class that does not implement IRule, assert exception message clearly identifies the type and interface requirement

### GAP-003 — REQ-EXP-009: Expression sandboxing (Gap)
**Test class:** `ExpressionEvaluatorTests`
**Tests needed:**
- `Evaluate_FileSystemAccess_ThrowsOrReturnsError` — expression attempts `System.IO.File.ReadAllText(...)` syntax
- `Evaluate_ReflectionAccess_ThrowsOrReturnsError` — expression attempts `typeof(Object).GetMethod(...)` syntax
- `Evaluate_NetworkAccess_ThrowsOrReturnsError` — expression attempts Uri or WebClient syntax
- Document that NCalc's sandboxed design prevents these by default (if confirmed, tests become validation of NCalc behavior)

### GAP-004 — REQ-FLT-015: Multi-rule last-wins merge (Partial)
**Test class:** `FilterEngineTests`
**Tests needed:**
- `FilterEngine_TwoRulesMatchSameState_DuplicateKey_LastRuleAttributeWins` — state matches rule1 (sets `ranking=low`) and rule2 (sets `ranking=high`); assert final `ranking=high`
- `FilterEngine_TwoRulesMatchSameState_UniqueKeys_BothAttributesMerged` — assert both attributes present when keys differ

### GAP-005 — REQ-FLT-027: Attribute visual distinction in exports (Partial)
**Test class:** `ExporterTests`
**Tests needed:**
- `DotExporter_StateWithAttributes_AttributesSeparatedFromVariablesInLabel`
- `GraphMlExporter_StateWithAttributes_AttributesSeparatedFromVariablesInLabel`
- `MermaidExporter_StateWithAttributes_AttributesSeparatedFromVariablesInLabel`
- Each: build a state with both variables and attributes; export; assert output contains a visual separator (e.g., `---`, `\n--` or similar divider convention) between variable lines and attribute lines

### GAP-006 — Duplicate transitions (Known TODO in code)
**Test class:** `StateMachineBuilderTests`
**Tests needed:**
- `Build_MultipleRulesProducingSameTransition_NoDuplicateTransitionsInMachine` — two rules produce the same source→target state pair; assert exactly one transition in machine

### GAP-007 — BFS/DFS exploration equivalence
**Test class:** `StateMachineShapeTests` or new `ExplorationStrategyTests`
**Tests needed (per `prd-exploration-strategy-equivalence-tests.md`):**
- For each sample topology (linear, loopback, branch, merge, hybrid): assert that BFS and DFS produce machines with identical state sets and transition sets (order-independent comparison)

### GAP-008 — Sample data round-trip validation
**Test class:** `GenbuildVerificationTests` (extend) or new `SampleDataRoundTripTests`
**Tests needed:**
- For each pair of `build_*.json` + `machine_*.json` in sampledata: load build definition, run builder, compare output machine to expected machine JSON (state count, transition count, topology)
- Currently partially covered by `GenbuildVerificationTests`; extend to cover all 12 topologies

---

## 9. Test Execution Summary Template

```
# Test Execution Report — StateMaker

## Run Info
- Date: [execution date]
- Branch: [branch name]
- Commit: [SHA]
- Environment: [developer machine / CI]
- .NET SDK: 6.0.x
- Trigger: [manual / PR / push]
- Duration: [total time]

## Results Summary
| Type         | Total | Passed | Failed | Skipped | Duration |
|--------------|-------|--------|--------|---------|----------|
| Unit         |       |        |        |         |          |
| Integration  |       |        |        |         |          |
| System/E2E   |       |        |        |         |          |
| Oracle/Reg.  |       |        |        |         |          |
| TOTAL        |       |        |        |         |          |

## Coverage
- Line:     ___ %  (target ≥ 95%)
- Branch:   ___ %  (target ≥ 90%)
- Methods:  ___ %

## Failed Tests
[Detailed failure analysis for each failed test]

## Risk Items
[Any new risks identified during testing]
```

---

## 10. Defect Report Template

| ID | Severity | Req ID | Test | Description | Root Cause | Fix | Status |
|----|----------|--------|------|-------------|------------|-----|--------|
| BUG-001 | Critical | REQ-??? | TC-??? | | | | Open |

---

## 11. CI Pipeline Configuration (Recommended)

```yaml
# .github/workflows/test.yml
name: Test Suite
on: [push, pull_request]

jobs:
  test:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      - name: Setup .NET
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '6.0.x'

      - name: Restore
        run: dotnet restore

      - name: Build (warnings as errors)
        run: dotnet build --no-restore --configuration Release

      - name: Unit & Integration Tests
        run: |
          dotnet test src/StateMaker.Tests/StateMaker.Tests.csproj \
            --no-build \
            --configuration Release \
            --collect:"XPlat Code Coverage" \
            --results-directory ./reports/coverage \
            --logger "trx;LogFileName=results.trx"

      - name: Coverage Gate
        run: |
          dotnet tool install -g dotnet-reportgenerator-globaltool
          reportgenerator \
            -reports:"reports/coverage/**/coverage.cobertura.xml" \
            -targetdir:"reports/coverage/html" \
            -reporttypes:"Html;Cobertura" \
            "-assemblyfilters:+StateMaker"
          # Fail if line coverage < 95%
          # (configure thresholds in reportgenerator or use custom script)

      - name: Upload Reports
        uses: actions/upload-artifact@v4
        with:
          name: test-reports
          path: reports/
```

---

*Test Plan version 1.0 — StateMaker v0.x.x-beta*
*Owner: WayneRoseberryGit*
*Last updated: 2026-04-13*
