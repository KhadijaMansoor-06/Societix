namespace Societix.Services;

/// <summary>
/// Notice-board content filter.
///
/// DSA: Infix-to-Postfix conversion (Shunting-Yard algorithm) used to evaluate
/// boolean filter rules expressed as infix expressions.
///
/// Example rule:  "spam AND (hate OR violence) AND NOT university"
/// This is converted to postfix: "spam hate violence OR AND university NOT AND"
/// and evaluated against the token set of the post body.
///
/// Computer Networking concept (Application layer): this mirrors application-layer
/// deep packet inspection (DPI) — content is examined at the payload level and
/// policy rules are applied before the data is accepted into the system.
/// </summary>
public sealed class ContentFilterService
{
    // ── Banned terms (extend as needed) ───────────────────────────────
    private static readonly string[] BannedTerms =
    {
        "spam", "scam", "porn", "hate", "violence", "drugs", "weapon", "hack",
        "phish", "malware", "exploit", "nsfw", "offensive"
    };

    // ── Infix expression tokenizer ────────────────────────────────────
    private static List<string> Tokenize(string expr)
    {
        var tokens = new List<string>();
        var sb = new System.Text.StringBuilder();
        foreach (char c in expr.ToUpperInvariant())
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
            }
            else
            {
                if (sb.Length > 0) { tokens.Add(sb.ToString()); sb.Clear(); }
                if (!char.IsWhiteSpace(c)) tokens.Add(c.ToString());
            }
        }
        if (sb.Length > 0) tokens.Add(sb.ToString());
        return tokens;
    }

    // ── Operator precedence (Shunting-Yard) ───────────────────────────
    private static int Prec(string op) => op switch
    {
        "NOT" => 3,
        "AND" => 2,
        "OR" => 1,
        _ => 0
    };

    private static bool IsOp(string t) => t is "AND" or "OR" or "NOT";

    /// <summary>
    /// Converts an infix boolean expression to postfix (Reverse Polish Notation).
    /// Operators: AND, OR, NOT.  Operands: keyword tokens.
    /// Uses the Shunting-Yard algorithm — O(n) time, O(n) space.
    /// </summary>
    public static List<string> InfixToPostfix(string infixExpr)
    {
        var output = new List<string>();
        var opStack = new Stack<string>();   // operator stack

        foreach (var token in Tokenize(infixExpr))
        {
            if (token == "(")
            {
                opStack.Push(token);
            }
            else if (token == ")")
            {
                while (opStack.Count > 0 && opStack.Peek() != "(")
                    output.Add(opStack.Pop());
                if (opStack.Count > 0) opStack.Pop();   // discard "("
            }
            else if (IsOp(token))
            {
                while (opStack.Count > 0 && IsOp(opStack.Peek()) && Prec(opStack.Peek()) >= Prec(token))
                    output.Add(opStack.Pop());
                opStack.Push(token);
            }
            else
            {
                output.Add(token);   // keyword operand
            }
        }
        while (opStack.Count > 0) output.Add(opStack.Pop());
        return output;
    }

    /// <summary>Evaluates a postfix boolean expression against a set of content tokens.</summary>
    private static bool EvaluatePostfix(List<string> postfix, HashSet<string> contentTokens)
    {
        var evalStack = new Stack<bool>();
        foreach (var token in postfix)
        {
            if (token == "AND")
            {
                bool b = evalStack.Pop(); bool a = evalStack.Pop();
                evalStack.Push(a && b);
            }
            else if (token == "OR")
            {
                bool b = evalStack.Pop(); bool a = evalStack.Pop();
                evalStack.Push(a || b);
            }
            else if (token == "NOT")
            {
                bool a = evalStack.Pop();
                evalStack.Push(!a);
            }
            else
            {
                evalStack.Push(contentTokens.Contains(token));
            }
        }
        return evalStack.Count > 0 && evalStack.Pop();
    }

    /// <summary>
    /// Checks a post body against the built-in banned-term rule and any custom rule expression.
    /// Returns (isFiltered, reason).
    /// </summary>
    public static (bool IsFiltered, string? Reason) Check(string body, string? customRule = null)
    {
        var bodyUpper = body.ToUpperInvariant();
        var bodyTokens = new HashSet<string>(
            bodyUpper.Split(new char[] { ' ', '\n', '\r', '\t', '.', ',', '!', '?' },
                System.StringSplitOptions.RemoveEmptyEntries),
            StringComparer.OrdinalIgnoreCase);

        // Check banned terms (simple hash lookup — O(1) per term)
        foreach (var term in BannedTerms)
        {
            if (bodyTokens.Contains(term.ToUpperInvariant()))
                return (true, $"Content contains prohibited term: '{term}'");
        }

        // Evaluate custom rule via Infix→Postfix if provided
        if (!string.IsNullOrWhiteSpace(customRule))
        {
            var postfix = InfixToPostfix(customRule);
            if (EvaluatePostfix(postfix, bodyTokens))
                return (true, $"Content matched policy rule: {customRule}");
        }

        return (false, null);
    }
}
