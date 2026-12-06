namespace CSProlog.Site.Layout;

/// <summary>
/// The pages of the Learn Prolog tutorial, in reading order.
/// </summary>
public static class LearnChapters
{
    /// <summary>
    /// A page of the tutorial.
    /// </summary>
    /// <param name="Href">The address of the page, relative to the base address of the site.</param>
    /// <param name="Title">The title shown in the navigation.</param>
    /// <param name="Part">The part of the tutorial that the page belongs to, or an empty string for the start page.</param>
    public sealed record Chapter(string Href, string Title, string Part);

    /// <summary>
    /// Gets all pages of the tutorial, in reading order.
    /// </summary>
    public static IReadOnlyList<Chapter> All { get; } =
    [
        new("learn", "Learn Prolog", ""),
        new("learn/introduction", "1. Introduction", "How Prolog thinks"),
        new("learn/facts-and-queries", "2. Facts and queries", "How Prolog thinks"),
        new("learn/rules", "3. Rules", "How Prolog thinks"),
        new("learn/recursion", "4. Recursion", "How Prolog thinks"),
        new("learn/terms-and-unification", "5. Terms and unification", "How Prolog thinks"),
        new("learn/lists", "6. Lists", "How Prolog thinks"),
        new("learn/arithmetic", "7. Arithmetic", "How Prolog thinks"),
        new("learn/backtracking", "8. Searching by backtracking", "Search and control"),
        new("learn/negation-and-cut", "9. Negation and cut", "Search and control"),
        new("learn/collecting-solutions", "10. Collecting solutions", "Search and control"),
        new("learn/life-board", "11. The board", "Project 1. The Game of Life"),
        new("learn/life-rules", "12. The rules", "Project 1. The Game of Life"),
        new("learn/life-running", "13. Running and drawing", "Project 1. The Game of Life"),
        new("learn/dcg", "14. Grammar rules", "Text and grammar rules"),
        new("learn/characters", "15. Text as characters", "Text and grammar rules"),
        new("learn/markdown-document", "16. The document as a term", "Project 2. Markdown to HTML"),
        new("learn/markdown-blocks", "17. Reading blocks", "Project 2. Markdown to HTML"),
        new("learn/markdown-inline", "18. Reading inside a line", "Project 2. Markdown to HTML"),
        new("learn/markdown-html", "19. Writing HTML", "Project 2. Markdown to HTML"),
        new("learn/differences", "C#Prolog and other Prolog systems", "Appendix"),
    ];

    /// <summary>
    /// Finds the position of a page in <see cref="All"/>, or -1 if it is not a page of the tutorial.
    /// </summary>
    /// <param name="href">The address of the page, relative to the base address of the site.</param>
    public static int IndexOf(string href)
    {
        for (var i = 0; i < All.Count; i++)
        {
            if (All[i].Href == href)
            {
                return i;
            }
        }
        return -1;
    }
}
