using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using SpecTreeGenerator.Common.Models;
using SpecTreeGenerator.Pipeline;

namespace SpecTreeGenerator.Cli
{
    /// <summary>
    /// Command-line entry point for generating an optimized spec tree from an
    /// existing codebase. Designed for embedding by downstream tools such as
    /// CitizenCodeLab project import.
    ///
    /// Usage:
    ///   spectree --source &lt;dir&gt; [--output &lt;dir&gt;] [--docs &lt;dir&gt;] [--json-only] [--max-minutes N] [--max-depth N] [--mistral-api-key KEY]
    ///   spectree check --tree &lt;dir&gt;
    /// </summary>
    public static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "check")
            {
                return await RunCheckAsync(args);
            }

            string? source = null;
            var output = Directory.GetCurrentDirectory();
            string? docs = null;
            var jsonOnly = false;
            var maxMinutes = 5;
            int? maxDepth = null;
            var mistralKey = Environment.GetEnvironmentVariable("MISTRAL_API_KEY") ?? string.Empty;

            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--source":
                        source = Value(args, ref i);
                        break;
                    case "--output":
                        output = Value(args, ref i);
                        break;
                    case "--docs":
                        docs = Value(args, ref i);
                        break;
                    case "--json-only":
                        jsonOnly = true;
                        break;
                    case "--max-minutes":
                        maxMinutes = int.TryParse(Value(args, ref i), out var minutes) ? minutes : 5;
                        break;
                    case "--max-depth":
                        // 0 or negative means unbounded (null), matching the
                        // hierarchy policy: depth is dynamic, bounded in practice
                        // by the per-node and total prompt budgets, not a fixed cap.
                        maxDepth = int.TryParse(Value(args, ref i), out var depth) && depth > 0 ? depth : null;
                        break;
                    case "--mistral-api-key":
                        mistralKey = Value(args, ref i);
                        break;
                    case "--help" or "-h":
                        Console.Out.WriteLine("Usage: spectree --source <dir> [--output <dir>] [--docs <dir>] [--json-only] [--max-minutes N] [--max-depth N] [--mistral-api-key KEY]");
                        Console.Out.WriteLine("       spectree check --tree <dir>");
                        return 0;
                    default:
                        Console.Error.WriteLine($"Unknown argument: {args[i]}");
                        Console.Error.WriteLine("Usage: spectree --source <dir> [--output <dir>] [--docs <dir>] [--json-only] [--max-minutes N] [--max-depth N] [--mistral-api-key KEY]");
                        Console.Error.WriteLine("       spectree check --tree <dir>");
                        return 2;
                }
            }

            if (string.IsNullOrEmpty(source) || !Directory.Exists(source))
            {
                Console.Error.WriteLine("Error: --source must point to an existing directory.");
                return 2;
            }

            await RunAsync(source, output, docs, jsonOnly, maxMinutes, maxDepth, mistralKey);
            return 0;
        }

        private static string Value(string[] args, ref int i)
        {
            if (i + 1 >= args.Length)
            {
                throw new ArgumentException($"Missing value for {args[i]}");
            }
            i++;
            return args[i];
        }

        private static async Task<int> RunCheckAsync(string[] args)
        {
            string? treeDir = null;
            for (var i = 1; i < args.Length; i++)
            {
                if (args[i] == "--tree")
                {
                    treeDir = Value(args, ref i);
                }
                else
                {
                    Console.Error.WriteLine($"Unknown argument: {args[i]}");
                    Console.Error.WriteLine("Usage: spectree check --tree <dir>");
                    return 2;
                }
            }

            if (string.IsNullOrEmpty(treeDir) || !Directory.Exists(treeDir))
            {
                Console.Error.WriteLine("Error: --tree must point to an existing directory containing spectree.json.");
                return 2;
            }

            var violations = Guardrails.SpecTreeCheck.Run(treeDir);
            foreach (var v in violations)
            {
                Console.Error.WriteLine($"deny: {v}");
            }

            Console.Out.WriteLine(violations.Count == 0
                ? "spectree check: OK"
                : $"spectree check: {violations.Count} violation(s)");
            return violations.Count == 0 ? 0 : 1;
        }

        private static async Task RunAsync(
            string source,
            string output,
            string? docs,
            bool jsonOnly,
            int maxMinutes,
            int? maxDepth,
            string mistralKey)
        {
            Console.Error.WriteLine($"SpecTreeGenerator: analyzing {source}");

            var config = new OptimizationPipelineConfig
            {
                SourceCodeDirectory = source,
                OutputDirectory = output,
                OptimizerConfig = new HierarchyOptimizerConfig
                {
                    MaxOptimizationTimeMinutes = Math.Max(1, maxMinutes),
                    MaxHierarchyDepth = maxDepth
                },
                MistralApiKey = mistralKey
            };

            if (docs != null && Directory.Exists(docs))
            {
                foreach (var file in Directory.EnumerateFiles(docs, "*", SearchOption.AllDirectories))
                {
                    var ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext is ".md" or ".html" or ".htm" or ".txt" or ".docx")
                    {
                        config.DocumentationFiles.Add(file);
                    }
                }
            }

            var pipeline = new OptimizationPipeline();
            pipeline.ProgressUpdated += (_, e) => Console.Error.WriteLine($"[{e.Stage}] {e.Message} ({e.ProgressPercentage:0}%)");

            var result = await pipeline.RunAsync(config);

            if (jsonOnly)
            {
                foreach (var filePath in result.OutputFilePaths)
                {
                    if (File.Exists(filePath))
                    {
                        File.Delete(filePath);
                    }
                }
            }

            Console.Error.WriteLine($"Spec tree written to {result.SpecTreeJsonPath}");
            Console.Out.WriteLine(result.SpecTreeJsonPath);
        }
    }
}