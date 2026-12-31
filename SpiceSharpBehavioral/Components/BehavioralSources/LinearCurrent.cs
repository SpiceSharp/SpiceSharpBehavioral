using SpiceSharp.Simulations;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace SpiceSharp.Components.BehavioralSources
{
    /// <summary>
    /// A small-signal current that isn't a variable of the solver, but that is a linear function of those variables.
    /// </summary>
    public class LinearCurrent
    {
        /// <summary>
        /// Gets the solver variables that the current depends on, and the derivatives of the current to them.
        /// </summary>
        public IReadOnlyList<(IVariable<Complex> Variable, Func<Complex> Derivative)> Derivatives { get; }

        /// <summary>
        /// Gets the part of the current that doesn't depend on any variable, or <c>null</c> if there is none.
        /// </summary>
        public Func<Complex> Constant { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="LinearCurrent"/> class.
        /// </summary>
        /// <param name="constant">The part that doesn't depend on any variable, can be <c>null</c>.</param>
        /// <param name="derivatives">The variables and their derivatives.</param>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="derivatives"/> is <c>null</c>.</exception>
        public LinearCurrent(Func<Complex> constant, params (IVariable<Complex> Variable, Func<Complex> Derivative)[] derivatives)
        {
            Constant = constant;
            Derivatives = derivatives.ThrowIfNull(nameof(derivatives));
        }
    }
}
