namespace CSProlog.Test;

public class FloatTest
{
    [Test]
    public void Value_IsKept()
    {
        new Float(1.5).Value.Is(1.5);
    }

    [TestCase(double.NaN)]
    [TestCase(double.PositiveInfinity)]
    [TestCase(double.NegativeInfinity)]
    public void Constructor_RejectsANumberThatIsNotFinite(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Float(value));
    }

    [Test]
    public void Equals_IsByValue()
    {
        new Float(1.5).Equals(new Float(1.5)).IsTrue();
        new Float(1.5).GetHashCode().Is(new Float(1.5).GetHashCode());
        new Float(1.5).Equals(new Float(2.5)).IsFalse();
        new Float(1.0).Equals(new Integer(1)).IsFalse();
        new Float(0.0).Equals(new Float(-0.0)).IsFalse();
    }

    [TestCase(1.0, "1.0")]
    [TestCase(1.5, "1.5")]
    [TestCase(-2.25, "-2.25")]
    [TestCase(0.1, "0.1")]
    [TestCase(-0.0, "-0.0")]
    [TestCase(100.0, "100.0")]
    [TestCase(123.456, "123.456")]
    [TestCase(0.0001, "0.0001")]
    [TestCase(0.00001, "1.0e-5")]
    [TestCase(123456789012345.0, "123456789012345.0")]
    [TestCase(1e15, "1.0e15")]
    [TestCase(1.25e16, "1.25e16")]
    [TestCase(1.5e-7, "1.5e-7")]
    [TestCase(1.7976931348623157e308, "1.7976931348623157e308")]
    public void ToString_IsTheShortestTextThatReadsBack(double value, string expected)
    {
        new Float(value).ToString().Is(expected);
    }
}
