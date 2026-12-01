using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>轻量知识库：读取 ai/knowledge/*.md，按关键词/二元词打分返回引用。</summary>
public sealed class AiKnowledgeService
{
    private readonly List<Chunk> _chunks = [];
    private static readonly HashSet<string> StopTerms =
        new(StringComparer.OrdinalIgnoreCase) { "请问", "怎么", "什么", "如何", "这个", "那个", "一下", "可以", "是否", "的", "了", "吗", "呢", "啊", "the", "and", "for" };

    public AiKnowledgeService()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "ai", "knowledge");
        if (!Directory.Exists(dir)) return;
        foreach (var file in Directory.GetFiles(dir, "*.md").OrderBy(x => x, StringComparer.Ordinal))
        {
            try
            {
                Parse(File.ReadAllText(file), Path.GetFileNameWithoutExtension(file));
            }
            catch
            {
                // 知识库加载失败不阻断启动
            }
        }
    }

    public List<AiCitation> Search(string question, int limit = 3)
    {
        if (_chunks.Count == 0 || string.IsNullOrWhiteSpace(question)) return [];
        var terms = Terms(question);
        if (terms.Count == 0) return [];

        return _chunks
            .Select(chunk =>
            {
                var keywordHits = chunk.Keywords.Count(k => question.Contains(k, StringComparison.OrdinalIgnoreCase));
                var covered = terms.Count(t => chunk.Text.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                                               chunk.Keywords.Any(k => k.Contains(t, StringComparison.OrdinalIgnoreCase)));
                var titleHit = terms.Any(t => chunk.Title.Contains(t, StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
                var score = keywordHits * 4 + covered * 10.0 / terms.Count + titleHit * 2;
                return (Chunk: chunk, Score: score);
            })
            .Where(x => x.Score >= 3)
            .OrderByDescending(x => x.Score)
            .Take(Math.Clamp(limit, 1, 10))
            .Select((x, i) => new AiCitation(i + 1, x.Chunk.DisplayTitle, x.Chunk.Text))
            .ToList();
    }

    public string BuildSystemPrompt(List<AiCitation> citations, List<string> tools)
    {
        var kb = citations.Count == 0
            ? "（无匹配知识库条目）"
            : string.Join("\n\n", citations.Select(x => $"[{x.Index}] {x.Title}\n{x.Doc}"));
        var toolText = tools.Count == 0 ? "（无可用工具结果）" : string.Join(", ", tools);
        return $"""
            你是「数科羽」校园羽毛球助手。请基于下列知识库条目和用户问题作答，语气简洁友好。
            如知识库没有依据，请明确说明不确定，不要编造规则。
            可用数据工具：{toolText}

            知识库：
            {kb}
            """;
    }

    private void Parse(string markdown, string slug)
    {
        var title = slug;
        var keywords = new List<string>();
        var sectionTitle = "";
        var body = new List<string>();

        void Flush()
        {
            if (body.Count == 0) return;
            var text = string.Join('\n', body).Trim();
            if (text.Length > 900) text = text[..900];
            _chunks.Add(new Chunk(title, sectionTitle, keywords, text));
            body.Clear();
        }

        var index = 0;
        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("# ") && !line.StartsWith("## "))
            {
                Flush();
                title = line[2..].Trim();
                index = 0;
            }
            else if (line.StartsWith("关键词：") || line.StartsWith("关键词:"))
            {
                Flush();
                var value = line[(line.IndexOf('：') >= 0 ? line.IndexOf('：') + 1 : line.IndexOf(':') + 1)..];
                keywords = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            }
            else if (line.StartsWith("## "))
            {
                Flush();
                sectionTitle = line[3..].Trim();
                index++;
            }
            else if (line.Length > 0)
            {
                body.Add(line);
            }
        }
        Flush();
    }

    private static List<string> Terms(string text)
    {
        var result = new List<string>();
        var cleaned = new string(text.Where(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c)).ToArray());
        foreach (var word in cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word.Length < 2 || StopTerms.Contains(word)) continue;
            if (word.All(c => c > 127))
            {
                for (var i = 0; i + 1 < word.Length; i++)
                {
                    var bigram = word.Substring(i, 2);
                    if (!StopTerms.Contains(bigram)) result.Add(bigram);
                }
            }
            else
            {
                result.Add(word);
            }
        }
        return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private sealed record Chunk(string Title, string Section, List<string> Keywords, string Text)
    {
        public string DisplayTitle => string.IsNullOrWhiteSpace(Section) ? Title : Title + " · " + Section;
    }
}
