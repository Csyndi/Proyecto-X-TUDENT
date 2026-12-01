using Jint;
using Jint.Runtime;
using Markdig;
using Markdig.Extensions.Mathematics;
using Markdig.Parsers.Inlines;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Microsoft.AspNetCore.Html;

namespace XTudent.Services;

public static class CardFormatting
{
    private static readonly MarkdownPipeline Pipeline = BuildPipeline();

    public static IHtmlContent Render(string text)
    {
        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        Pipeline.Setup(renderer);
        var math = new FormulaRendering();
        renderer.ObjectRenderers.Replace<HtmlMathInlineRenderer>(new InlineFormulaRenderer(math));
        renderer.ObjectRenderers.Replace<HtmlMathBlockRenderer>(new BlockFormulaRenderer(math));
        renderer.Render(Markdown.Parse(text, Pipeline));
        return new HtmlString(writer.ToString());
    }

    private static MarkdownPipeline BuildPipeline()
    {
        var builder = new MarkdownPipelineBuilder().DisableHtml().UseMathematics();
        builder.InlineParsers.TryRemove<LinkInlineParser>();
        builder.InlineParsers.TryRemove<AutolinkInlineParser>();
        return builder.Build();
    }

    private sealed class InlineFormulaRenderer(FormulaRendering math) : HtmlObjectRenderer<MathInline>
    {
        protected override void Write(HtmlRenderer renderer, MathInline inline) =>
            math.Write(renderer, inline.Content.ToString(), display: false);
    }

    private sealed class BlockFormulaRenderer(FormulaRendering math) : HtmlObjectRenderer<MathBlock>
    {
        protected override void Write(HtmlRenderer renderer, MathBlock block) =>
            math.Write(renderer, block.Lines.ToString(), display: true);
    }

    private sealed class FormulaRendering
    {
        private static readonly Lazy<string> ScriptSource = new(() =>
        {
            using var resource = typeof(CardFormatting).Assembly.GetManifestResourceStream("XTudent.KaTeX")!;
            using var reader = new StreamReader(resource);
            return reader.ReadToEnd() + """

                ;function renderCardFormula(source, display) {
                    return katex.renderToString(source, {
                        output: "mathml", displayMode: display, throwOnError: true,
                        trust: false, strict: "error", maxExpand: 80, maxSize: 5
                    });
                }
                """;
        });
        private Engine? engine;
        private int attemptCount;

        public void Write(HtmlRenderer renderer, string formula, bool display)
        {
            if (formula.Length <= 600 && ++attemptCount <= 8)
            {
                try
                {
                    engine ??= new Engine(options => options
                        .LimitMemory(64_000_000)
                        .TimeoutInterval(TimeSpan.FromMilliseconds(850)))
                        .Execute(ScriptSource.Value);
                    var markup = engine.Invoke("renderCardFormula", formula, display).AsString();
                    if (markup.Length <= 40_000)
                    {
                        renderer.Write(markup);
                        return;
                    }
                }
                catch (Exception error) when (error is JavaScriptException or TimeoutException or MemoryLimitExceededException)
                {
                }
            }
            renderer.Write("<code>");
            renderer.WriteEscape(formula);
            renderer.Write("</code>");
        }
    }
}
