using System.Linq.Expressions;

namespace StrataCore.Workspace.Data;

/// <summary>
/// Combines predicates into a single expression that query providers such as YesSql can translate,
/// by rewriting their parameters instead of invoking them.
/// </summary>
public static class PredicateBuilder
{
    public static Expression<Func<T, bool>> Or<T>(IReadOnlyList<Expression<Func<T, bool>>> predicates)
    {
        ArgumentNullException.ThrowIfNull(predicates);

        if (predicates.Count == 0)
        {
            throw new ArgumentException("At least one predicate is required.", nameof(predicates));
        }

        var parameter = predicates[0].Parameters[0];
        var body = predicates[0].Body;

        for (var i = 1; i < predicates.Count; i++)
        {
            var rewritten = new ParameterReplacer(predicates[i].Parameters[0], parameter).Visit(predicates[i].Body);
            body = Expression.OrElse(body, rewritten);
        }

        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    private sealed class ParameterReplacer : ExpressionVisitor
    {
        private readonly ParameterExpression _from;
        private readonly ParameterExpression _to;

        public ParameterReplacer(ParameterExpression from, ParameterExpression to)
        {
            _from = from;
            _to = to;
        }

        protected override Expression VisitParameter(ParameterExpression node)
            => node == _from ? _to : base.VisitParameter(node);
    }
}
