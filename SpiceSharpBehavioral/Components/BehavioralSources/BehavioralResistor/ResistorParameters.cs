using SpiceSharp.Attributes;
using SpiceSharp.ParameterSets;

namespace SpiceSharp.Components.BehavioralResistorBehaviors
{
    /// <summary>
    /// Parameters that are specific to a <see cref="BehavioralResistor"/>.
    /// </summary>
    /// <seealso cref="ParameterSet"/>
    [GeneratedParameters]
    public partial class ResistorParameters : ParameterSet<ResistorParameters>
    {
        /// <summary>
        /// Gets or sets the smallest resistance that is used as the slope of the voltage to the current while
        /// iterating. Use 0 to always use the exact slope.
        /// </summary>
        /// <value>
        /// The minimum resistance in ohm.
        /// </value>
        /// <remarks>
        /// The resistance can be 0 for the initial guess, e.g. if it is proportional to a voltage. This would short any
        /// voltage source in parallel and make the matrix singular. The value of the expression itself isn't limited,
        /// but resistances that are smaller than this can converge slowly if there is little other resistance in series.
        /// </remarks>
        [ParameterName("rmin"), ParameterInfo("The minimum resistance used as the slope while iterating", Units = "\u03a9")]
        [GreaterThanOrEquals(0), Finite]
        private double _minimumResistance = 1e-12;
    }
}
