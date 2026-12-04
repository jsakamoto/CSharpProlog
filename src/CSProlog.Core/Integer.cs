using System.Globalization;
using System.Numerics;

namespace CSProlog;

/// <summary>
/// A Prolog integer of any size.
/// </summary>
public sealed class Integer : Term
{
    /// <summary>
    /// Initializes a new integer with the given value.
    /// </summary>
    /// <param name="value">The value of the integer.</param>
    public Integer(BigInteger value) => this.Value = value;

    /// <summary>
    /// Gets the value of the integer.
    /// </summary>
    public BigInteger Value { get; }

    /// <inheritdoc/>
    public override bool Equals(Term? other) => other is Integer integer && this.Value == integer.Value;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(typeof(Integer), this.Value);

    /// <inheritdoc/>
    public override string ToString() => this.Value.ToString(CultureInfo.InvariantCulture);
}
