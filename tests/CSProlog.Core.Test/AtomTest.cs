namespace CSProlog.Test;

public class AtomTest
{
    [Test]
    public void Name_AcceptsAnyString([Values("socrates", "Hello World", "", "[]", "+")] string name)
    {
        new Atom(name).Name.Is(name);
    }

    [Test]
    public void Constructor_NullName_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Atom(null!));
    }

    [Test]
    public void Equals_SameName_IsTrue()
    {
        var atom1 = new Atom("foo");
        var atom2 = new Atom("foo");
        atom1.Equals(atom2).IsTrue();
        atom1.Equals((object)atom2).IsTrue();
        atom1.GetHashCode().Is(atom2.GetHashCode());
    }

    [Test]
    public void Equals_DifferentNameOrType_IsFalse()
    {
        new Atom("foo").Equals(new Atom("bar")).IsFalse();
        new Atom("1").Equals(new Integer(1)).IsFalse();
        new Atom("X").Equals(new Var("X")).IsFalse();
    }

    [TestCase("socrates", "socrates")]
    [TestCase("fooBar_1", "fooBar_1")]
    [TestCase("Hello World", "'Hello World'")]
    [TestCase("Socrates", "'Socrates'")]
    [TestCase("_x", "'_x'")]
    [TestCase("1st", "'1st'")]
    [TestCase("", "''")]
    [TestCase("[]", "[]")]
    [TestCase("{}", "{}")]
    [TestCase("!", "!")]
    [TestCase(";", ";")]
    [TestCase(",", "','")]
    [TestCase("|", "'|'")]
    [TestCase("+", "+")]
    [TestCase("=..", "=..")]
    [TestCase(".", "'.'")]
    [TestCase("it's", @"'it\'s'")]
    [TestCase(@"a\b", @"'a\\b'")]
    [TestCase("line\nbreak", @"'line\nbreak'")]
    [TestCase("tab\there", @"'tab\there'")]
    public void ToString_QuotesWhenNeeded(string name, string expected)
    {
        new Atom(name).ToString().Is(expected);
    }
}
