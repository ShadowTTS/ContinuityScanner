using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Continuity.Core
{
    public static class AutoDocumenter
    {
        public static string GenerateFileCheatSheet(string code, string fileName)
        {
            var tree = CSharpSyntaxTree.ParseText(code);
            var root = tree.GetRoot();
            var sb = new StringBuilder();

            sb.AppendLine($"# 🕵️ Forensic Explanation: {fileName}");
            sb.AppendLine($"**Analysis Type:** Deep Static Behavior Scan\n");

            // --- 1. ARCHITECTURE SUMMARY ---
            var classDecl = root.DescendantNodes().OfType<ClassDeclarationSyntax>().FirstOrDefault();
            if (classDecl != null)
            {
                sb.AppendLine("## 🏗️ Architecture & Purpose");

                // Inheritance implies role
                if (classDecl.BaseList != null)
                {
                    var bases = classDecl.BaseList.Types.Select(t => t.ToString());
                    sb.AppendLine($"This component operates as a **{string.Join(" / ", bases)}**.");
                }
                else
                {
                    sb.AppendLine("This appears to be a standalone logic component or data structure.");
                }

                // Field analysis for state
                var fields = root.DescendantNodes().OfType<FieldDeclarationSyntax>().ToList();
                bool hasState = fields.Any(f => !f.Modifiers.ToString().Contains("const") && !f.Modifiers.ToString().Contains("readonly"));
                sb.AppendLine(hasState ? "- **Stateful:** It maintains internal memory that changes over time."
                                       : "- **Stateless:** It appears to function deterministically (pure logic).");
                sb.AppendLine("\n---");
            }

            // --- 2. CRITICAL DEPENDENCY MAP (What links to what) ---
            sb.AppendLine("## 🔗 Critical Dependencies (The 'Nerve Center')");
            sb.AppendLine("These are the external tools and data structures this file relies on. **If these break, this file crashes.**\n");

            var fieldsAndProps = root.DescendantNodes().OfType<MemberDeclarationSyntax>()
                                     .Where(m => m is FieldDeclarationSyntax || m is PropertyDeclarationSyntax);

            foreach (var member in fieldsAndProps)
            {
                string type = "";
                string name = "";

                if (member is FieldDeclarationSyntax f)
                {
                    type = f.Declaration.Type.ToString();
                    name = f.Declaration.Variables.First().Identifier.Text;
                }
                else if (member is PropertyDeclarationSyntax p)
                {
                    type = p.Type.ToString();
                    name = p.Identifier.Text;
                }

                if (string.IsNullOrWhiteSpace(name)) continue;

                // Infer purpose based on type
                string role = "Data Holder";
                if (type.Contains("List") || type.Contains("Dictionary")) role = "Data Collection (Crucial Storage)";
                else if (type.Contains("Service") || type.Contains("Manager")) role = "External System Controller";
                else if (type.Contains("Timer")) role = "Time-Based Trigger";
                else if (type.Contains("Client")) role = "Network Interface";

                sb.AppendLine($"* `{name}` ({type}): **{role}**");
            }
            sb.AppendLine();

            // --- 3. LOGIC FLOW ANALYSIS (What does what) ---
            sb.AppendLine("## ⚡ Logic Flow & Behavior Analysis");

            var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>();

            // Identify the "Public Face" vs "Internal Gears"
            var publicMethods = methods.Where(m => m.Modifiers.Any(mod => mod.IsKind(SyntaxKind.PublicKeyword)));
            var privateMethods = methods.Where(m => !m.Modifiers.Any(mod => mod.IsKind(SyntaxKind.PublicKeyword)));

            sb.AppendLine($"### 🌐 Public Interface ({publicMethods.Count()} Entry Points)");
            foreach (var method in publicMethods) AnalyzeMethod(method, sb, root);

            if (privateMethods.Any())
            {
                sb.AppendLine($"\n### 🔒 Internal Machinery ({privateMethods.Count()} Helper Functions)");
                foreach (var method in privateMethods) AnalyzeMethod(method, sb, root);
            }

            return sb.ToString();
        }

        private static void AnalyzeMethod(MethodDeclarationSyntax method, StringBuilder sb, SyntaxNode root)
        {
            string name = method.Identifier.Text;
            var body = method.Body?.ToString() ?? "";

            sb.AppendLine($"#### `{name}`");

            // 1. Infer Functionality (What does it do?)
            var capabilities = new List<string>();
            if (body.Contains("if") || body.Contains("switch")) capabilities.Add("Makes Decisions");
            if (body.Contains("for") || body.Contains("while")) capabilities.Add("Processes Bulk Data");
            if (body.Contains("try") && body.Contains("catch")) capabilities.Add("Handles Errors Safety");
            if (body.Contains("await ")) capabilities.Add("Performs Async Operations (I/O)");
            if (body.Contains("lock")) capabilities.Add("Thread-Safe Synchronization");

            if (capabilities.Any())
                sb.AppendLine($"- **Capabilities:** {string.Join(", ", capabilities)}");
            else
                sb.AppendLine("- **Capabilities:** Simple Pass-Through / Getter");

            // 2. Cross-References (What does it link to?)
            // We look for invocations of OTHER methods inside THIS method
            var invocations = method.DescendantNodes().OfType<InvocationExpressionSyntax>();
            var localCalls = new HashSet<string>();

            foreach (var call in invocations)
            {
                // Try to find the name of the method being called
                var calledMethod = call.Expression.ToString();
                // Strip "this." or arguments
                if (calledMethod.Contains(".")) calledMethod = calledMethod.Split('.').Last();

                // Check if this called method exists in the file (internal link)
                if (root.DescendantNodes().OfType<MethodDeclarationSyntax>().Any(m => m.Identifier.Text == calledMethod))
                {
                    localCalls.Add(calledMethod);
                }
            }

            if (localCalls.Any())
            {
                sb.AppendLine($"- **Triggers:** Calls `{string.Join("`, `", localCalls)}`");
            }

            // 3. Complexity/Fragility Check
            int complexity = method.DescendantNodes().Count(n => n is IfStatementSyntax || n is SwitchStatementSyntax || n is WhileStatementSyntax);
            if (complexity > 5)
            {
                sb.AppendLine("- **⚠️ CRITICAL:** High complexity detected. Changes here risk breaking logic logic.");
            }

            // 4. Input Analysis (What is needed?)
            if (method.ParameterList.Parameters.Any())
            {
                var paramsList = method.ParameterList.Parameters.Select(p => p.Identifier.Text);
                sb.AppendLine($"- **Requires:** {string.Join(", ", paramsList)}");
            }

            sb.AppendLine();
        }
    }
}