namespace CSProlog.Syntax.Test;

public class WriteTest
{
    private static string Output(string query)
    {
        var engine = new PrologEngine();
        var output = new StringWriter();
        engine.SetOutput(output);
        engine.Solve(query).ToList();
        return output.ToString();
    }

    [Test]
    public void WriteAndWriteq()
    {
        Output("write('hello world').").Is("hello world");
        Output("writeq('hello world').").Is("'hello world'");
        Output("writeq([a, 'B', 1]).").Is("[a,'B',1]");
        Output("writeq(f(x, y)).").Is("f(x,y)");
        Output("write(a), nl, write(b).").Is("a" + Environment.NewLine + "b");
    }

    [Test]
    public void Operators()
    {
        Output("writeq(1 + 2 * 3).").Is("1+2*3");
        Output("writeq((1 + 2) * 3).").Is("(1+2)*3");
        Output("writeq(1 - (2 - 3)).").Is("1-(2-3)");
        Output("writeq((a :- b, c)).").Is("a:-b,c");
        Output("writeq(f((a, b))).").Is("f((a,b))");
        Output("writeq(f((a :- b))).").Is("f((a:-b))");
        Output("writeq(\\+ a).").Is("\\+a");
        Output("writeq(a = b).").Is("a=b");
        Output("writeq(1 mod 2).").Is("1 mod 2");
        Output("writeq({a, b}).").Is("{a,b}");
        Output("writeq(- a).").Is("-a");
    }

    [Test]
    public void MinusAndNumbers()
    {
        Output("writeq(- 1).").Is("- 1");
        Output("writeq(-(-1)).").Is("- -1");
        Output("writeq(-(-(1))).").Is("- - 1");
        Output("writeq(1 - -1).").Is("1- -1");
        Output("writeq(-1).").Is("-1");
        Output("writeq(- (1 + 2)).").Is("-(1+2)");
    }

    [Test]
    public void Floats()
    {
        Output("write(1.5).").Is("1.5");
        Output("X is 4 / 2, write(X).").Is("2.0");
        Output("X is 10.0 ** 20, write(X).").Is("1.0e20");
        Output("writeq(-1.5).").Is("-1.5");
        Output("writeq(- 1.5).").Is("- 1.5");
        Output("writeq(1 - -1.5).").Is("1- -1.5");
        Output("writeq(f(1.5, [0.25])).").Is("f(1.5,[0.25])");
        Output("write_canonical(1.0e-7).").Is("1.0e-7");
    }

    [Test]
    public void Tab_RejectsAFloat()
    {
        this.WriteTerm_Errors("tab(1.5).", "type_error(integer,1.5)");
    }

    [Test]
    public void Variables()
    {
        Output("writeq(f(X, Y, X)).").Is("f(_G1,_G2,_G1)");
        Output("writeq('$VAR'(1)), write(' '), writeq('$VAR'(27)).").Is("B B1");
    }

    // The writer follows the bindings of the running query itself, instead of copying the term first.
    [Test]
    public void Bindings_AreFollowedWhileWriting()
    {
        Output("X = f(Y, Z), Y = [1|T], T = [2], writeq(X).").Is("f([1,2],_G1)");
        Output("X = - Y, Y = 1, writeq(X).").Is("- 1");
        Output("X = '$VAR'(N), N = 1, print(X).").Is("B");
    }

    [Test]
    public void CyclicTerms_ThrowInsteadOfLooping()
    {
        // The double negation keeps the cyclic term out of the solution, which cannot be read.
        Output("\\+ \\+ (X = f(X), catch(writeq(X), error(type_error(acyclic_term, _), _), write(caught))).").Is("caught");
        Output("\\+ \\+ (L = [a|L], catch(write(L), error(type_error(acyclic_term, _), _), write(caught))).").Is("caught");
        Output("X = f(Y, Y), Y = g(a), writeq(X).").Is("f(g(a),g(a))");
    }

    [Test]
    public void WriteCanonical()
    {
        Output("write_canonical(1 + 'A').").Is("+(1,'A')");
        Output("write_canonical('$VAR'(1)).").Is("'$VAR'(1)");
    }

    [Test]
    public void WriteTerm_Options()
    {
        // "+" and "$" are both symbol characters, so a space keeps them from reading as one atom.
        Output("write_term('a b' + '$VAR'(1), []).").Is("a b+ $VAR(1)");
        Output("write_term('a b' + '$VAR'(1), [quoted(true)]).").Is("'a b'+'$VAR'(1)");
        Output("write_term('a b' + '$VAR'(1), [ignore_ops(true)]).").Is("+(a b,$VAR(1))");
        Output("write_term('a b' + '$VAR'(1), [numbervars(true)]).").Is("a b+B");
        Output("write_term('a b' + '$VAR'(1), [quoted(true), ignore_ops(true), numbervars(false)]).").Is("+('a b','$VAR'(1))");
    }

    [TestCase("write_term(a, foo).", "type_error(list,foo)")]
    [TestCase("write_term(a, [quoted(true)|_]).", "instantiation_error")]
    [TestCase("write_term(a, [_]).", "instantiation_error")]
    [TestCase("write_term(a, [bad(true)]).", "domain_error(write_option,bad(true))")]
    [TestCase("write_term(a, [quoted(maybe)]).", "domain_error(write_option,quoted(maybe))")]
    public void WriteTerm_Errors(string query, string formal)
    {
        var engine = new PrologEngine();
        var exception = Assert.Throws<PrologException>(() => engine.Solve(query).ToList())!;
        var error = exception.ErrorTerm.IsInstanceOf<Compound>();
        error.Name.Is("error");
        engine.FormatTerm(error.Arguments[0]).Is(formal);
    }

    [Test]
    public void Print_WritesLikeWriteq()
    {
        Output("print(['a b', 1 + 2, '$VAR'(0)]).").Is("['a b',1+2,A]");
    }

    [Test]
    public void Tab()
    {
        Output("write(a), tab(3), write(b).").Is("a   b");
        Output("write(a), tab(1 + 1), write(b).").Is("a  b");
        Output("write(a), tab(0), write(b).").Is("ab");
    }

    // A wrong count must be a Prolog error, which catch/3 catches, not a .NET exception that ends the query.
    [TestCase("catch(tab(-1), _, true).")]
    [TestCase("catch(tab(10000000000), _, true).")]
    public void Tab_WrongCountDoesNotEndTheQuery(string query)
    {
        new PrologEngine().Solve(query).Count().Is(1);
    }

    [TestCase("tab(-1).", "domain_error(not_less_than_zero,-1)")]
    [TestCase("tab(10000000000).", "representation_error(max_integer)")]
    [TestCase("tab(foo).", "type_error(evaluable,foo/0)")]
    public void Tab_Errors(string query, string formal) => this.WriteTerm_Errors(query, formal);

    [Test]
    public void OperatorAtomsNextToAnOperator()
    {
        Output("writeq(+(-, a)).").Is("(-)+a");
        Output("writeq(- = a).").Is("(-)=a");
        Output("writeq(a = -).").Is("a=(-)");
        Output("writeq(f(-, +)).").Is("f(-,+)");
        Output("writeq([-]).").Is("[-]");
    }

    [Test]
    public void FormatTerm()
    {
        var engine = new PrologEngine();
        engine.FormatTerm(new Compound("+", new Integer(1), new Atom("a b"))).Is("1+'a b'");
        engine.FormatTerm(new Compound("+", new Integer(1), new Atom("a b")), quoted: false).Is("1+a b");
    }

    [TestCase("f(X, 'A b', [1, 2|T], {x})")]
    [TestCase("a :- b, (c ; d -> e)")]
    [TestCase("- (1) + - - a")]
    [TestCase("1 - -1 - (2 - 3)")]
    [TestCase("f(;, '|', '[]', [], {}, '{}'(x))")]
    [TestCase("\\+ (a, b)")]
    [TestCase("(-) + a")]
    [TestCase("f(1.5, -0.25, 1.0e20, 1.0e-7, - 1.5, 1 - -1.5, 0.0, -0.0, - -0.0)")]
    public void RoundTrip(string text)
    {
        var engine = new PrologEngine();
        var original = engine.Solve($"Value = ({text}).").Single()["Value"];
        var written = engine.FormatTerm(original);
        var reread = engine.Solve($"Value = ({written}).").Single()["Value"];
        IsVariant(reread, original).IsTrue($"'{written}' was read back as '{engine.FormatTerm(reread)}'.");
    }

    // The terms are the same except for a one-to-one renaming of variables. Reading text again makes new variables.
    private static bool IsVariant(Term left, Term right)
    {
        var leftToRight = new Dictionary<Var, Var>(ReferenceEqualityComparer.Instance);
        var rightToLeft = new Dictionary<Var, Var>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<(Term Left, Term Right)>([(left, right)]);
        while (pending.TryPop(out var pair))
        {
            switch (pair)
            {
                case (Var a, Var b):
                    if (!ReferenceEquals(leftToRight.GetValueOrDefault(a, b), b) || !ReferenceEquals(rightToLeft.GetValueOrDefault(b, a), a))
                    {
                        return false;
                    }
                    leftToRight[a] = b;
                    rightToLeft[b] = a;
                    break;
                case (Compound a, Compound b) when a.Name == b.Name && a.Arguments.Count == b.Arguments.Count:
                    for (var i = 0; i < a.Arguments.Count; i++)
                    {
                        pending.Push((a.Arguments[i], b.Arguments[i]));
                    }
                    break;
                case (Atom or Integer or Float, Atom or Integer or Float) when pair.Left.Equals(pair.Right):
                    break;
                default:
                    return false;
            }
        }
        return true;
    }
}
