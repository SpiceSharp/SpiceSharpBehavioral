# SpiceSharpBehavioral
This library extends [Spice#](https://github.com/SpiceSharp/SpiceSharp) with behavioral components for modelling electronic circuits: components that are described by an expression or by a transfer function.

## Documentation
The API can be found [here](https://spicesharp.github.io/SpiceSharpBehavioral/).

## Installation
Spice#.Behavioral is available as a NuGet package.

[![NuGet](https://img.shields.io/nuget/v/SpiceSharpBehavioral.svg)](https://www.nuget.org/packages/SpiceSharpBehavioral/)

```
dotnet add package SpiceSharpBehavioral
```

The library targets .NET Standard 2.0.

## Quickstart

```csharp
using System;
using SpiceSharp;
using SpiceSharp.Components;
using SpiceSharp.Simulations;

namespace Example
{
    class Program
    {
        static void Main(string[] args)
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", 0.0),
                new BehavioralVoltageSource("B1", "out", "0", "V(in)^2+2"));

            var dc = new DC("dc", "V1", -1, 1, 0.1);
            foreach (int _ in dc.Run(ckt, DC.ExportSweep))
            {
                Console.WriteLine(dc.GetVoltage("out"));
            }
        }
    }
}
```

## Components

### Described by an expression

| Component | The expression describes |
|:---|:---|
| `BehavioralVoltageSource` | The voltage, in volt |
| `BehavioralCurrentSource` | The current, in ampere |
| `BehavioralResistor` | The resistance, in ohm |
| `BehavioralCapacitor` | The **charge**, in coulomb. The voltage across the capacitor is `x`, so a capacitor of 1 uF is `1u*x` |

### Described by a transfer function

| Component | Input | Output |
|:---|:---|:---|
| `LaplaceVoltageControlledVoltageSource` | Voltage | Voltage |
| `LaplaceVoltageControlledCurrentSource` | Voltage | Current |
| `LaplaceCurrentControlledVoltageSource` | Current through a voltage source | Voltage |
| `LaplaceCurrentControlledCurrentSource` | Current through a voltage source | Current |

The numerator and denominator are the coefficients of the polynomials in *s*, starting with the constant term. An optional delay in seconds can be added as the last argument. For example, a low-pass filter 1 / (1 + 0.001 *s*) is:

```csharp
new LaplaceVoltageControlledVoltageSource("E1", "out", "0", "in", "0",
    new[] { 1.0 }, new[] { 1.0, 1e-3 });
```

## Expressions

**Voltages and currents**
- `V(a)` is the voltage of node *a*, and `V(a,b)` is the voltage between nodes *a* and *b*.
- `I(V1)` is the current through component *V1*.

**Numbers** can have a Spice suffix: `f`, `p`, `n`, `u`, `mil`, `m`, `k`, `x` or `meg`, `g` and `t`. They are not case-sensitive, so `1M` is 0.001 and `1Meg` is 1,000,000.

**Operators**
- Arithmetic: `+`, `-`, `*`, `/`, `%` and `^` (power)
- Comparison: `==`, `!=`, `<`, `>`, `<=` and `>=`
- Logic: `&&`, `||`, `!` and `condition ? a : b`

**Functions**, of which these are the main ones:

| | |
|:---|:---|
| Exponents and logarithms | `exp`, `log` and `ln` (both natural), `log10`, `db`, `sqrt`, `square`, `pow`, `pwr`, `pwrs` |
| Trigonometry | `sin`, `cos`, `tan`, `asin`, `acos`, `atan`, `atan2`, `sinh`, `cosh`, `tanh`, `atanh`, `hypot` |
| Rounding and limiting | `abs`, `sgn`, `floor`, `ceil`, `nint`, `round`, `min`, `max`, `limit` |
| Steps and piecewise-linear | `u`, `u2`, `uramp`, `if`, `pwl`, `table`, `tbl` |
| Time | `ddt` (derivative), `idt` (integral) |
| Random | `rnd`, `rand` |

**Variables**, of which these are the main ones: `time`, `temperature` (in kelvin), `gmin`, `pi`, `e`, `boltz`, `planck`, `echarge` and `kelvin` (0 K in degrees Celsius).

You can add your own functions and variables by handling the `RealBuilderCreated` and `ComplexBuilderCreated` events of the component's `Parameters`, or use your own parser by setting `ParseAction`.

If the argument of your function depends on a voltage or current, then you also need to handle its derivative. For example, the derivative of `foo(x)` to its first argument is the function `dfoo(0)`.

## How does it work?
The parser parses expressions into functions. It automatically constructs the derivatives to other unknown variables (e.g. `V(in)`), to be able to correctly load the Y-matrix and the right-hand side vector each iteration. Still, there are some things it *cannot* prevent:

- **Unsolvable circuits** can occur. It becomes possible to bias circuits in impossible situations. For example, a component that generates power instead of dissipating it can cause the simulator to throw cryptic exceptions as the circuit experiences a meltdown.
- **Unstable circuits** can occur. Nonlinear devices are notorious when it comes to convergence or numerical stability. For example, the exponential curve of a diode is known to converge very slowly, so Spice# implements a number of "tricks" to aid convergence. Using this library means that these "tricks" are now up to you to implement.

Please use the library with care.

## Current build status

| Platform | Status |
|:---|-------:|
| Windows | [![Windows Tests](https://github.com/SpiceSharp/SpiceSharpBehavioral/actions/workflows/test-windows.yml/badge.svg)](https://github.com/SpiceSharp/SpiceSharpBehavioral/actions/workflows/test-windows.yml) |
| Linux | [![Linux Tests](https://github.com/SpiceSharp/SpiceSharpBehavioral/actions/workflows/test-linux.yml/badge.svg)](https://github.com/SpiceSharp/SpiceSharpBehavioral/actions/workflows/test-linux.yml) |
| macOS | [![MacOS Tests](https://github.com/SpiceSharp/SpiceSharpBehavioral/actions/workflows/test-macos.yml/badge.svg)](https://github.com/SpiceSharp/SpiceSharpBehavioral/actions/workflows/test-macos.yml) |

## Aim of Spice#.Behavioral

The aim is to provide an easier way of prototyping models in the Spice# simulator. While it is technically possible for anyone to extend Spice# with custom models and components to have full control over its behaviors, Spice#.Behavioral takes away a lot of that work.

Advantages:

- No prior knowledge needed about Newton-Raphson, Modified Nodal Analysis, etc.
- No need for calculating derivatives by hand for models.
- Changing models is likely easier and faster.

Disadvantages:

- General performance can be sub-optimal.
- It may be unclear for inexperienced users why a simulation became unstable or badly behaved.
