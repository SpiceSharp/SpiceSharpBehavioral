using SpiceSharp.Behaviors;

namespace SpiceSharp.Components.BehavioralSources
{
    /// <summary>
    /// A frequency behavior without a branch current, that can describe its current using the variables of the solver.
    /// Implement this to allow behavioral components to use the current in small-signal analysis.
    /// </summary>
    public interface ILinearCurrentBehavior : IFrequencyBehavior
    {
        /// <summary>
        /// Gets the small-signal current. The functions can be evaluated at any time while loading, also before
        /// the behavior itself is loaded.
        /// </summary>
        LinearCurrent LinearCurrent { get; }
    }
}
