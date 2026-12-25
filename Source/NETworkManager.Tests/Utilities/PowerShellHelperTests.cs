using System.Management.Automation.Language;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class PowerShellHelperTests
{
    [Theory]
    [InlineData("Webserver")]
    [InlineData("Bob's server")]
    [InlineData("Bob\u2019s server")]
    [InlineData("\u2018a\u2019 \u201Ab\u201B")]
    [InlineData("x\u2019; Get-Process; \u2019")]
    public void ValueStaysASingleString(string value)
    {
        var script = $"'{PowerShellHelper.EscapeSingleQuotes(value)}'";

        var ast = Parser.ParseInput(script, out _, out var errors);

        Assert.Empty(errors);

        // One string with the value, no other statement
        var statement = Assert.Single(ast.EndBlock.Statements);
        var expression = Assert.IsType<CommandExpressionAst>(Assert.Single(Assert.IsType<PipelineAst>(statement).PipelineElements));

        Assert.Equal(value, Assert.IsType<StringConstantExpressionAst>(expression.Expression).Value);
    }
}
