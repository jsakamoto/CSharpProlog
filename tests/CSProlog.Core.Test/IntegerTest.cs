using System.Numerics;

namespace CSProlog.Test;

public class IntegerTest
{
    [Test]
    public void Value_IsKept()
    {
        new Integer(42).Value.Is(new BigInteger(42));
        var big = BigInteger.Pow(10, 30);
        new Integer(big).Value.Is(big);
    }

    [Test]
    public void Equals_IsByValue()
    {
        new Integer(42).Equals(new Integer(42)).IsTrue();
        new Integer(42).GetHashCode().Is(new Integer(42).GetHashCode());
        new Integer(42).Equals(new Integer(43)).IsFalse();
    }

    [Test]
    public void ToString_IsDecimal()
    {
        new Integer(42).ToString().Is("42");
        new Integer(-7).ToString().Is("-7");
        new Integer(BigInteger.Pow(10, 30)).ToString().Is("1000000000000000000000000000000");
    }
}
