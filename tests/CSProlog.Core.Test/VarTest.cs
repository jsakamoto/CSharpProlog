namespace CSProlog.Test;

public class VarTest
{
    [Test]
    public void Name_ValidName_IsAccepted([Values("X", "Abc", "X1", "Foo_Bar", "_", "_x", "_Foo1")] string name)
    {
        new Var(name).Name.Is(name);
    }

    [Test]
    public void Constructor_InvalidName_Throws([Values("x", "1X", "X-1", "My Var", "", "Xé")] string name)
    {
        var exception = Assert.Throws<ArgumentException>(() => new Var(name));
        exception.ParamName.Is("name");
    }

    [Test]
    public void Constructor_NullName_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Var(null!));
    }

    [Test]
    public void Equals_IsByInstance()
    {
        var x1 = new Var("X");
        var x2 = new Var("X");
        x1.Equals(x1).IsTrue();
        x1.Equals(x2).IsFalse();
    }

    [Test]
    public void ToString_IsName()
    {
        new Var("Who").ToString().Is("Who");
    }
}
