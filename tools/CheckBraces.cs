#!/usr/bin/env dotnet
#:property PublishAot=false
#:package Microsoft.CodeAnalysis.CSharp@5.9.0

using System.Diagnostics;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// IDE0011 skips some chained statements and only checks files in the current build.
var git = new ProcessStartInfo("git")
{
    ArgumentList = { "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "*.cs" },
    RedirectStandardOutput = true,
};
using var process = Process.Start(git)!;
var paths = process.StandardOutput.ReadToEnd().Split('\0', StringSplitOptions.RemoveEmptyEntries);
process.WaitForExit();
if (process.ExitCode != 0 || paths.Length == 0)
{
    throw new InvalidOperationException("Run the brace check from the repository root with Git installed.");
}

var options = new CSharpParseOptions(LanguageVersion.Latest)
    .WithFeatures(new Dictionary<string, string> { ["FileBasedProgram"] = "true" });
int violations = 0;
foreach (string path in paths.Where(File.Exists))
{
    var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(path), options, path);
    foreach (var statement in tree.GetRoot().DescendantNodes().OfType<StatementSyntax>())
    {
        if (statement is BlockSyntax)
        {
            continue;
        }

        bool needsBraces = statement.Parent switch
        {
            ElseClauseSyntax => statement is not IfStatementSyntax,
            IfStatementSyntax or ForStatementSyntax or CommonForEachStatementSyntax or
                WhileStatementSyntax or DoStatementSyntax or UsingStatementSyntax or
                FixedStatementSyntax or LockStatementSyntax => true,
            _ => false
        };
        if (needsBraces)
        {
            int line = statement.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            Console.Error.WriteLine($"{path}({line}): error IDE0011: Add braces around the statement.");
            violations++;
        }
    }
}

Console.WriteLine($"{violations} missing brace pairs.");
return violations == 0 ? 0 : 1;
