namespace CSProlog.Test;

public class TermTest
{
    [Test]
    public void CreateList_NoItems_IsEmptyListAtom()
    {
        var list = Term.CreateList();
        list.IsInstanceOf<Atom>().Name.Is("[]");
    }

    [Test]
    public void CreateList_IsNestedCells()
    {
        var a = new Atom("a");
        var b = new Atom("b");
        var expected = new Compound(".", a, new Compound(".", b, new Atom("[]")));
        Term.CreateList(a, b).Equals(expected).IsTrue();
    }

    [Test]
    public void CreateList_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Term.CreateList(null!));
        Assert.Throws<ArgumentNullException>(() => Term.CreateList(new Atom("a"), null!));
    }

    [Test]
    public void LongList_DoesNotOverflowTheStack()
    {
        var items = Enumerable.Range(0, 200_000).Select(n => (Term)new Integer(n)).ToArray();
        var list1 = Term.CreateList(items);
        var list2 = Term.CreateList(items);

        list1.Equals(list2).IsTrue();
        list1.GetHashCode().Is(list2.GetHashCode());
        list1.ToString().StartsWith("[0, 1, 2, ", StringComparison.Ordinal).IsTrue();
        list1.ToString().EndsWith(", 199999]", StringComparison.Ordinal).IsTrue();
    }
}
