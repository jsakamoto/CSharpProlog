namespace CSProlog.Test;

public class CompoundTest
{
    [Test]
    public void NameAndArguments_AreKept()
    {
        var socrates = new Atom("socrates");
        var compound = new Compound("mortal", socrates);
        compound.Name.Is("mortal");
        compound.Arguments.Is(socrates);
    }

    [Test]
    public void Constructor_NoArguments_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Compound("foo"));
    }

    [Test]
    public void Constructor_NullName_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Compound(null!, new Atom("a")));
    }

    [Test]
    public void Constructor_NullArgument_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Compound("foo", new Atom("a"), null!));
    }

    [Test]
    public void Arguments_AreCopied()
    {
        Term[] source = [new Atom("a"), new Atom("b")];
        var compound = new Compound("f", source);
        source[0] = new Atom("changed");
        compound.Arguments.Is(new Atom("a"), new Atom("b"));
        (compound.Arguments is Term[]).IsFalse();
    }

    [Test]
    public void Equals_IsStructural()
    {
        var x = new Var("X");
        var compound1 = new Compound("f", new Atom("a"), new Compound("g", new Integer(1)), x);
        var compound2 = new Compound("f", new Atom("a"), new Compound("g", new Integer(1)), x);
        compound1.Equals(compound2).IsTrue();
        compound1.GetHashCode().Is(compound2.GetHashCode());

        compound1.Equals(new Compound("f", new Atom("a"), new Compound("g", new Integer(1)), new Var("X"))).IsFalse();
        compound1.Equals(new Compound("h", new Atom("a"), new Compound("g", new Integer(1)), x)).IsFalse();
        compound1.Equals(new Compound("f", new Atom("a"), new Compound("g", new Integer(1)))).IsFalse();
        new Compound("f", new Atom("a")).Equals(new Atom("f")).IsFalse();
    }

    [Test]
    public void ToString_IsCanonical()
    {
        new Compound("mortal", new Atom("socrates")).ToString().Is("mortal(socrates)");
        new Compound("f", new Var("X"), new Atom("Hello World"), new Integer(42)).ToString().Is("f(X, 'Hello World', 42)");
        new Compound("+", new Integer(1), new Integer(2)).ToString().Is("+(1, 2)");
        new Compound("Hello World", new Atom("x")).ToString().Is("'Hello World'(x)");
        new Compound("f", new Compound("g", new Compound("h", new Atom("a")))).ToString().Is("f(g(h(a)))");
        new Compound(",", new Atom("a"), new Atom("b")).ToString().Is("','(a, b)");
    }

    [Test]
    public void ToString_Lists()
    {
        Term.CreateList(new Atom("a"), new Atom("b"), new Atom("c")).ToString().Is("[a, b, c]");
        new Compound(".", new Atom("a"), new Compound(".", new Atom("b"), new Var("T"))).ToString().Is("[a, b|T]");
        new Compound(".", new Atom("a"), new Atom("b")).ToString().Is("[a|b]");
        Term.CreateList(Term.CreateList(new Atom("a")), Term.CreateList()).ToString().Is("[[a], []]");
    }
}
