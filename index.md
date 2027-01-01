# Home

<p align="center"><img width="150px" src="api/images/logo_full.svg" alt="SpiceSharp" /></p>

Spice#.Behavioral extends [Spice#](https://github.com/SpiceSharp/SpiceSharp) with behavioral components for modelling electronic circuits: components that are described by an expression or by a transfer function.

## Installation
Spice#.Behavioral is available as a [NuGet package](https://www.nuget.org/packages/SpiceSharpBehavioral/).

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
|:----------|:-------------------------|
| **[BehavioralVoltageSource](xref:SpiceSharp.Components.BehavioralVoltageSource)** | The voltage, in volt |
| **[BehavioralCurrentSource](xref:SpiceSharp.Components.BehavioralCurrentSource)** | The current, in ampere |
| **[BehavioralResistor](xref:SpiceSharp.Components.BehavioralResistor)** | The resistance, in ohm |
| **[BehavioralCapacitor](xref:SpiceSharp.Components.BehavioralCapacitor)** | The **charge**, in coulomb. The voltage across the capacitor is `x`, so a capacitor of 1 uF is `1u*x` |

### Described by a transfer function

| Component | Input | Output |
|:----------|:------|:-------|
| **[LaplaceVoltageControlledVoltageSource](xref:SpiceSharp.Components.LaplaceVoltageControlledVoltageSource)** | Voltage | Voltage |
| **[LaplaceVoltageControlledCurrentSource](xref:SpiceSharp.Components.LaplaceVoltageControlledCurrentSource)** | Voltage | Current |
| **[LaplaceCurrentControlledVoltageSource](xref:SpiceSharp.Components.LaplaceCurrentControlledVoltageSource)** | Current through a voltage source | Voltage |
| **[LaplaceCurrentControlledCurrentSource](xref:SpiceSharp.Components.LaplaceCurrentControlledCurrentSource)** | Current through a voltage source | Current |

The [readme](README.md) describes the syntax of the expressions and how to specify a transfer function.

## API
The API can be found [here](api/index.md).
