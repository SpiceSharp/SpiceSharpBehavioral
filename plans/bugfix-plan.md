# Bug fix plan

This plan covers the mistakes found while reviewing the library at commit `55e2eac`. All 676 tests passed at that commit, so every fix below also needs a test that fails before the fix.

Items marked **(read)** were found by reading the code and still need a failing test to confirm them. Everything else was reproduced against the built library.

Paths are relative to `SpiceSharpBehavioral/` unless they start with another project folder. Line numbers refer to `55e2eac`.

## Decisions

### D1. What does `x^y` mean for a negative `x`? (decided: follow ngspice)

`^` currently evaluates `|x|^y`, but its derivative is that of a true power, so value and slope disagree when `x < 0`. We follow the default mode of ngspice (`PTpowerH` and `PTpower` in `src/spicelib/parser/ptfuncs.c`). For `x < 0`:

| Exponent `y` | Value | Example |
|---|---|---|
| Whole number, within rounding error | `x^y` with `y` rounded | `(-2)^3 = -8`, `(-2)^2 = 4` |
| Anything else | `0` | `(-2)^2.5 = 0` |

- `pow(x, y)` behaves the same as `^`, as in ngspice. It currently returns `NaN` for a negative `x` with a fractional `y`.
- `x >= 0` doesn't change. This includes the fudge factor at `x = 0` with `y <= 0`, where ngspice differs.
- The slope to `x` is `y*x^(y-1)`, evaluated with the same rules. ngspice's own default-mode derivative uses `pwr` and has the wrong sign for odd exponents, so we don't copy that part.
- `pwr` and `pwrs` keep their meaning here, `|x|^y` and `sgn(x)*|x|^y`. In ngspice `pwr` is the signed one. Changing that would break existing netlists.

### D2. What should the Laplace `Delay` do? (decided: implement it)

The parameter is accepted by all four Laplace sources and never used.

We implement it, instead of throwing when a delay is set:

- AC is a multiplication by `exp(-s*td)`. The operating point doesn't change.
- Transient delays the output of the transfer function, using `Components.Distributed.DelayedSignal` of SpiceSharp. Delaying the input is equivalent, but would take derivatives of an interpolated signal.
- Corners in the input get a breakpoint after the delay.
- A negative or infinite delay throws.

## Order of work

The builder fixes come before the parser and derivative fixes because they are prerequisites:

- Fixing `vm(...)` in the parser produces `abs`, whose derivative uses `sgn`, and complex `sgn` currently crashes.
- Fixing `vp(...)` in the parser produces `arg`, whose derivative currently throws.
- Fixing `vdb(...)` in the parser produces `db`, which gives infinity for negative voltages in the real builders.

The one exception to the phase order is 2.1, which has to wait for 3.6.

Each numbered item is one commit containing the fix and its test.

## Phase 0: A test that finds this class of bug

- [x] **0.1 Compare derivatives with numerical ones.** Add a parametrised test that takes an expression and a bias point, and compares the result of `Derivatives` with a central difference. Cover every function in `DerivativesHelper.Defaults`, with positive and negative inputs. The existing tests only compare expression trees, which is how the wrong `hypot` rule ended up in the expected values. Add each failing case along with its fix in phase 3.
- [x] **0.2 Make `When_DBSource_Expect_Reference` test something.** It calls `op.Run(ckt)` without iterating the result, so nothing is simulated. Iterate it and assert the output. It can only pass after 2.1, so it is ignored until then.

## Phase 1: Builders

- [x] **1.1 Complex `sgn` and `round`** (`Builders/Functions/ComplexFunctionBuilderHelper.cs:129`, `:169`). Both pass a `Complex` where the generated code expects a number. Use `PushReal` for the argument of `sgn` and for the digit count of `round`, and convert the result of `sgn` back to `Complex`.
  Test: `sgn(-3)`, `round(1.234, 1)`, and `abs(V(a))` in AC.
- [x] **1.2 Long conditional expressions in the complex builder** (`Builders/Functions/ComplexILState.cs`, `Builders/Functions/ILState.cs:136`). Replace the short branch opcodes (`Br_S`, `Ble_S`, ...) with the long ones, as `RealILState` does.
  Test: a conditional, `&&` and `if()` with about 40 terms in a branch.
- [x] **1.3 Custom functions with three arguments** (`Builders/Functions/ILState.cs:243`). `_invoke2` is used for a `Func<T, T, T, T>`. Add an `_invoke3`.
  Test: a three-argument lambda that captures a variable.
- [x] **1.4 Overriding built-in functions** (`OnFunctionFound` in both function builder helpers). Return early if `args.Created` is already set, as the direct builders do.
  Test: a custom `sin` registered before the defaults.
- [x] **1.5 Case sensitivity of `RealBuilder`** (`Builders/Direct/RealBuilderHelper.cs:19`). Pass `StringComparer.OrdinalIgnoreCase`, as the other three builders do.
- [x] **1.6 `NodeReplacer` and property nodes** (`Builders/NodeReplacer.cs`). Return property nodes unchanged, and make `BuildNode` return `Node` instead of `double`. The second part changes a protected signature, so mention it in the release notes.
- [x] **1.7 `db` of a negative real value** **(read)** (`Builders/Direct/RealBuilderHelper.cs:61`, `Builders/Functions/RealFunctionBuilderHelper.cs:149`). It takes the logarithm of the value itself, which returns infinity below 0. Use the magnitude, as the complex versions do.
  Test: `db(-10)` is 20 in all four builders.
- [x] **1.8 `arg` of a negative real value** (`Builders/Direct/RealBuilderHelper.cs:60`, `Builders/Functions/RealFunctionBuilderHelper.cs:74`). It returns 0 in the real builders, but 180 or -180 in the complex ones, depending on the sign of a zero imaginary part. Return 180 in all of them.
  Test: `arg` of negative and positive values in all four builders, and `vp(...)` of a negative voltage.

## Phase 2: Parser and lexer

- [x] **2.1 `vr`, `vi`, `vm`, `vdb`, `vp` and the `i` versions** (`Parsers/Parser.cs:308`). Assign the created function node to `result`. Do this after 1.1, 1.7 and 3.6.
  Test: remove the `Ignore` attribute from `When_DBSource_Expect_Reference`, and cover the other functions.
- [x] **2.2 Identifiers at the end of an expression** (`Parsers/Lexer.cs:203`). The length check applies only to the first of the four character tests, so `x1` or `TIME` runs past the end. Put all four tests in parentheses after the length check.
- [x] **2.3 `&&` swallows a character** (`Parsers/Lexer.cs:147`). Remove the extra `Continue()`.
  Test: `1&&2`, `1&&23`, and a single `&` at the end of an expression.
- [x] **2.4 Logical not.** Handle `TokenType.Bang` in `ParseUnary`.
- [x] **2.5 Signed exponents.** Let the right side of `^` accept a sign, so `2^-1` parses. `-2^2` must stay `-(2^2)`.
- [x] **2.6 Properties, `@name[property]`** (`Parsers/Parser.cs:315`). Move to the next token before checking for `]`, and consume the `]`. This only fixes parsing: no builder evaluates property nodes yet, and that is outside this plan.
- [x] **2.7 `µ` as a unit prefix.** Accept it after a number in the lexer. Accept both Unicode characters (U+00B5 and U+03BC) there and in `SpiceHelper.ParseNumber`.
- [x] **2.8 `SpiceHelper.m()` and `SpiceHelper.T()`** (`Parsers/SpiceHelper.cs:167`, `:196`). Change the factors to `1e-3` and `1e12`.

## Phase 3: Derivatives

- [x] **3.1 `^` and `pow` for negative bases.** Implement D1. Value and derivative go in the same commit, so they never disagree.
  - Put the rule in `HelperFunctions.Pow` (`Builders/Functions.cs:192`), and add a complex version. That one applies the same rule when both arguments are real, and otherwise uses `Complex.Pow`.
  - Use it for `NodeTypes.Pow` in `RealBuilder.cs:53`, `ComplexBuilder.cs:54`, `RealILState.cs:150` and `ComplexILState.cs:149`, which now call `HelperFunctions.Power`. That function stays as it is for `pwr`.
  - Use it for `pow` in `ComplexBuilderHelper.cs:152` and `ComplexFunctionBuilderHelper.cs:164`, which now call `Complex.Pow`.
  - The slope to the base (`Parsers/Nodes/Derivatives.cs:86`) is already right once the value is. For the slope to the exponent, use `log(abs(x))` in `Derivatives.cs:87` and in the rule for `pow`, and update `DerivativesTests.cs:58`.

  Test: `x^2`, `x^3`, `x^-1` and `x^2.5` at -2 and 2, and `x^1` at 0, for `^` and `pow` in all four builders. Compare the slopes with numerical ones, and check the AC gain of `V(a)^2` and `V(a)^3` at a negative bias.
- [x] **3.2 Small constants treated as zero** (`Parsers/Nodes/Node.cs:164-245`). The operators simplify using `ConstantNode.Equals`, which has an absolute tolerance of 1e-12. Compare the literal exactly with 0 and 1 there.
  Test: `1p*V(a)`, `1e-14*exp(V(a))`, and a 1 pF behavioral capacitor in AC and transient.
- [x] **3.3 Derivatives that really are zero** (`Apply` and `Combine` in `Parsers/Nodes/Derivatives.cs`). Leave out `null` results instead of storing them, and return `null` when nothing remains.
  Test: `0*V(a)`.
- [x] **3.4 Chain rule** (`Parsers/Nodes/Derivatives.cs:177`). Replace `break` with `continue`. Functions with a variable in a later argument, such as `pwl` with a variable point, will then report a missing derivative function instead of silently using 0.
- [x] **3.5 `if()`.** Add a rule that returns a conditional node of the two derivatives. Without it, 3.4 makes `if()` throw.
- [x] **3.6 `arg`** (`Parsers/Nodes/DerivativesHelper.cs:52`). The rule reads a second argument that doesn't exist. Write it out from the real and imaginary parts, and return degrees, because `arg` does.
- [x] **3.7 `hypot`** (`:125`). Remove the factor 0.5, and correct the expected values in `DerivativesTests.cs:116`.
- [x] **3.8 `pwr` and `pwrs`** (`:90`, `:100`). The slope of `pwrs` to its base is `y*|x|^(y-1)`, so use `pwr` there. `pow` no longer shares this rule since 3.1. Use `log(abs(x))` for the exponent of `pwr` and `pwrs` **(read)**.
- [x] **3.9 `%`** (`Parsers/Nodes/Derivatives.cs:91`). The derivative of `a % b` to `b` is `-(a - a % b)/b`.
- [x] **3.10 `limit` with swapped limits** (`:141`). The value supports it, but the slope to the limits is 0. Cover both orders.
- [x] **3.11 Names that differ only in case** (`Parsers/Nodes/Derivatives.cs:222`). Combine the keys using `Variables.Comparer`.
  Test: `V(a)+V(A)`.
- [x] **3.12 `VariableNode.Equals`** (`Parsers/Nodes/VariableNode.cs`). Compare `NodeType` too, so `V(a)` and `I(a)` differ.

## Phase 4: Components

- [x] **4.1 `ddt()` in AC** (`InitializeParameters` and `Load` in the voltage and current source `Frequency.cs`, and in the resistor's **(read)**). Recalculate the contributions for each frequency point, as the capacitor does.
  Test: `ddt(V(a))` against `j*2*pi*f`.
- [x] **4.2 `ddt` and `idt` themselves in AC** (`Components/BehavioralSources/BuilderHelper.cs:200`). `V(a)*ddt(V(a))` throws because only the slopes are defined. Use the operating point value, which is 0 for both. `idt` is **(read)**.
- [x] **4.3 AC properties that are always 0.** Compute `ComplexCurrent` in the current source from its contributions, and `ComplexVoltage` in the resistor from its nodes. The powers then follow. This doesn't fix `I(...)` of a behavioral current source in AC, see 4.11.
- [x] **4.4 Second-order Laplace numerators in transient** (`Components/LaplaceSources/Time.cs:96`). Use `_dNumerator[i]`.
  Test: `s^2` high-pass against two first-order stages in cascade.
- [x] **4.5 Laplace delay** (`Components/LaplaceSources/Time.cs`, `Frequency.cs`, `Parameters.cs`). Implement D2.
  Test: all four sources in AC and transient, with delays longer and shorter than the timestep.
- [x] **4.6 Currents of Laplace sources.** `LaplaceVoltageControlledCurrentSource` claims to have a branch but never creates it, so replace `IBranchedBehavior` with a property `i`, which `I(...)` also uses. `LaplaceCurrentControlledVoltageSource` has a branch in transient but doesn't declare the interface, so add it.
  Test: the exported current and `I(...)` of both sources, and a current-controlled source that is controlled by the latter.
- [x] **4.7 `VariableNodeComparer.GetHashCode`** (`Components/BehavioralSources/VariableNodeComparer.cs:83`). Use `_variableComparer` for variables. Take the hash code from the comparers themselves, because lowering the case of the name depends on the culture.
  Test: a capacitor with `1n*(X)`, and names that differ in case for each type of node, also in a Turkish culture.
- [x] **4.8 Validation of `BehavioralResistor`.** Implement `IRuleSubject` with a path between its nodes, as the voltage source does. Unlike the voltage source, it doesn't fix the voltage between them.
  Test: a circuit whose only DC path runs through the resistor, and a floating node that is only used in its expression.
- [x] **4.9 Repeated parsing** (`Components/BehavioralSources/Parameters.cs:56`). Clear `_isDirty` after parsing.
  Test: the number of times that a simulation parses the expression, and parsing again after a change of the expression or the parse action, or after a failure.
- [x] **4.10 `idt_slope` in DC** (`Components/BehavioralSources/BuilderHelper.cs:93`, `:124`). It returned `1e12` for the operating point of a transient, and `1e-12` in simulations without an integration method. The intended value is `1e-12`: `idt` is constant in DC, and the comment next to `1e12` describes a large resistance. With `1e12`, the iterations stopped at a wrong operating point.
  Test: the operating point of a transient against that of `OP`, and `idt(V(out))` as an inductor.
- [x] **4.11 `I(...)` in AC of a component without a branch current** (`Components/BehavioralSources/BehavioralBindingContext.cs`, and the `Frequency.cs` of the four behavioral components). The current of an independent or behavioral current source, or of a resistor, isn't a variable of the solver, so its contribution was left out and the gain was always 0. The operating point was right, because it iterates. The current is now replaced by the variables that it depends on. This also covers voltage- and current-controlled current sources, and `LaplaceVoltageControlledCurrentSource`. SpiceSharp doesn't expose the nodes of its behaviors, so they are read from private fields. The currents of diodes and switches are still left out, but this now generates a warning.
  Test: the AC gain of `3*I(I1)`, `3*I(B1)` and `3*I(R1)`, with a behavioral current source as `B1`. Each type of current in each behavioral component, against the current of a voltage source in series. Also in a subcircuit and in a noise analysis.
- [x] **4.12 Timestep of Laplace sources with corners in the input** (`Components/LaplaceSources/Time.cs`). With an `s^2` or higher numerator and an input with corners, such as a pulse, the timestep collapsed to about 1e-15 s at the corners. The simulation then threw `TimestepTooSmallException`, or for `s^3` returned values that were off by orders of magnitude. First-order numerators failed too, once the input returned to 0. There were two causes: the truncation error of the derivatives of the input, which jump at a corner, and rounding errors that were amplified by each derivative. The source now integrates the states of the filter instead, and calculates the output from those.
  A numerator with a higher order than the denominator still needs derivatives of the input. A pure differentiator, with a constant as denominator, can still throw in SpiceSharp 3.2.0 if a pulse returns to 0. `ddt(V(in))` and a capacitor of 1 F across the source do the same. All of these work with SpiceSharp 3.3.0.
  Test: the filters from 4.4 with a pulse as input. First- to third-order high-pass filters against the exact response, for each integration method, with a delay, and after settling.
- [x] **4.13 Current of `LaplaceCurrentControlledCurrentSource`** (`Components/LaplaceSources/LaplaceCurrentControlledCurrentSource`). It had no branch and no property `i`, so `I(...)` of it threw. Add the property, as 4.6 does for the voltage-controlled one. Also implement `ILinearCurrentBehavior`, otherwise its current is left out in AC (4.11).
  Test: the exported current and `I(...)` in OP, transient and AC, with and without a delay. Also its current in each behavioral component in AC, as in 4.11.

## Phase 5: Documentation and package

- [ ] **5.1 README example.** It uses `ExportSimulationData`, which SpiceSharp 3.2 no longer has. Use the `foreach` over `Run` that the tests use.
- [ ] **5.2 NuGet metadata** (`Directory.Build.props`, `SpiceSharpBehavioral.csproj`). The title, description, project URL and repository URL describe SpiceSharp instead of this package.

## Changes users will notice

Mention these in the release notes:

- `vdb`, `vm`, `vp`, `vr`, `vi` and the current versions return what their name says instead of the plain voltage or current.
- `arg(x)`, and so `vp` and `ip`, is 180 for a negative real value instead of 0 (1.8).
- `x^y` changes for a negative `x`: odd exponents give a negative result, and fractional exponents give 0. `pow(x, y)` gives 0 instead of `NaN` for fractional exponents (3.1).
- `SpiceHelper.m()` and `SpiceHelper.T()` return different values.
- A Laplace delay takes effect, and a negative or infinite delay throws (4.5).
- Some expressions that silently had a zero derivative now throw (3.4).
- `NodeReplacer.BuildNode` has a different return type (1.6).
- `BehavioralContributions.Apply` is removed. Use `Load` instead (4.1).
- The behaviors of `LaplaceVoltageControlledCurrentSource` no longer have a `Branch`, which was always `null`. Use the property `i` instead (4.6).
- The operating point of a transient with `idt(...)` changes. It now matches that of `OP` (4.10).
- `I(...)` of a current source or resistor contributes to AC and noise analysis, where it was 0. For diodes and switches it is still 0, but generates a warning (4.11).
- Laplace sources can use different timepoints in a transient, because the input itself no longer limits the timestep (4.12).
- The package now depends on SpiceSharp 3.4.0. That version also changes the behavior and properties of several of its own models.
- The power `p` of a behavioral capacitor in a transient has the opposite sign. It is now positive when the capacitor absorbs power, as in AC and as for the capacitor of SpiceSharp 3.4.0.
- `BehavioralResistor` has a new parameter `rmin`, 1e-12 by default. It is the smallest resistance that is used as slope while iterating, because a resistance of 0 for the initial guess can make the matrix singular. Use 0 to always use the exact slope.
- `ParseAction` is only called again after `Expression` or `ParseAction` changes. A parse action that depends on anything else has to be assigned again as a new delegate (4.9).

## Done when

- Every item has a test that failed before its fix, except the documentation and package items in phase 5.
- The numerical derivative test from 0.1 covers all functions in `DerivativesHelper.Defaults`.
- The full test suite passes on Windows, Linux and macOS.
