namespace CSProlog;

/// <summary>
/// Builds the ISO standard error terms, wrapped in <see cref="PrologException"/>.
/// </summary>
internal static class PrologErrors
{
    public static PrologException InstantiationError() => Create(new Atom("instantiation_error"));

    public static PrologException TypeError(string type, Term culprit) => Create(new Compound("type_error", new Atom(type), culprit));

    public static PrologException ExistenceError(PredicateIndicator indicator) => Create(new Compound("existence_error", new Atom("procedure"), indicator.ToTerm()));

    public static PrologException PermissionError(string action, string type, Term culprit) => Create(new Compound("permission_error", new Atom(action), new Atom(type), culprit));

    public static PrologException EvaluationError(string error) => Create(new Compound("evaluation_error", new Atom(error)));

    public static PrologException DomainError(string domain, Term culprit) => Create(new Compound("domain_error", new Atom(domain), culprit));

    public static PrologException SyntaxError(string description) => Create(new Compound("syntax_error", new Atom(description)));

    public static PrologException RepresentationError(string flag) => Create(new Compound("representation_error", new Atom(flag)));

    public static PrologException ResourceError(string resource) => Create(new Compound("resource_error", new Atom(resource)));

    private static PrologException Create(Term formal) => new(new Compound("error", formal, new Var("_")));
}
