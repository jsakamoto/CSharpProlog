namespace CSProlog.Test;

/// <summary>
/// Short helpers to build terms in tests.
/// </summary>
internal static class TestTerms
{
    public static Atom A(string name) => new(name);

    public static Integer I(int value) => new(value);

    public static Float F(double value) => new(value);

    public static Compound C(string name, params Term[] arguments) => new(name, arguments);

    public static Compound Rule(Term head, Term body) => new(":-", head, body);

    public static Compound And(Term left, Term right) => new(",", left, right);

    public static Compound Error(this PrologException exception) => exception.ErrorTerm.IsInstanceOf<Compound>();

    public static void IsError(this PrologException exception, Term expectedFormal)
    {
        var error = Error(exception);
        error.Name.Is("error");
        error.Arguments.Count.Is(2);
        error.Arguments[0].Is(expectedFormal);
    }
}
