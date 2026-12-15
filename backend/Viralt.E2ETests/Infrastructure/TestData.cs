using System.Security.Cryptography;

namespace Viralt.E2ETests.Infrastructure;

/// <summary>Tasks of the E2E campaign (contracts/e2e-runner.md step 4).</summary>
[Flags]
public enum E2ETask
{
    None = 0,
    VisitPage = 1,      // type 1
    SecretCode = 2,     // type 8
    Question = 4,       // type 7
    InstagramVisit = 8, // type 52, brand profile
    All = VisitPage | SecretCode | Question | InstagramVisit,
}

public sealed record E2EParticipant(int Number, string Name, string Email, E2ETask Tasks, int? ReferredBy);

/// <summary>
/// Data of one run (data-model.md): runId <c>yyyyMMddHHmmss-xxxx</c>, organizer, 15 distinct participants
/// with different task combinations (so scores vary), the brand and the campaign. Everything carries the
/// runId, so runs never collide and each run's data is easy to find.
/// </summary>
public sealed class TestData
{
    private const string RANDOM_ALPHABET = "abcdefghijklmnopqrstuvwxyz0123456789";

    // Points per task: distinct values make the combinations give different scores.
    public const int VISIT_POINTS = 1;
    public const int CODE_POINTS = 5;
    public const int QUESTION_POINTS = 2;
    public const int INSTAGRAM_POINTS = 3;
    public const int PRIZE_QUANTITY = 2;

    /// <summary>Task combination per participant (1-based). Participant 2 enters with the ?ref= of participant 1.</summary>
    public static readonly IReadOnlyList<E2ETask> Combinations = new[]
    {
        E2ETask.All,                                                   // 1
        E2ETask.VisitPage | E2ETask.SecretCode,                        // 2 (ref of 1)
        E2ETask.VisitPage,                                             // 3
        E2ETask.Question,                                              // 4
        E2ETask.SecretCode | E2ETask.Question,                         // 5
        E2ETask.InstagramVisit,                                        // 6
        E2ETask.VisitPage | E2ETask.InstagramVisit,                    // 7
        E2ETask.SecretCode | E2ETask.Question | E2ETask.InstagramVisit, // 8
        E2ETask.None,                                                  // 9 (only registers)
        E2ETask.VisitPage | E2ETask.Question,                          // 10
        E2ETask.VisitPage | E2ETask.SecretCode | E2ETask.Question,     // 11
        E2ETask.Question | E2ETask.InstagramVisit,                     // 12
        E2ETask.SecretCode,                                            // 13
        E2ETask.VisitPage | E2ETask.SecretCode | E2ETask.InstagramVisit, // 14
        E2ETask.All,                                                   // 15
    };

    private static readonly string[] FirstNames =
    {
        "Ana", "Bruno", "Carla", "Diego", "Elisa", "Fábio", "Gabriela", "Heitor", "Isabela", "João",
        "Karina", "Lucas", "Marina", "Nicolas", "Olívia", "Pedro", "Quésia", "Rafael", "Sofia", "Tiago",
    };

    public string RunId { get; }
    public string Domain { get; }
    public string OrganizerName { get; }
    public string OrganizerEmail { get; }
    public string OrganizerPassword { get; }
    public string BrandName { get; }
    public string BrandWebsite { get; }
    public string InstagramHandle { get; }
    public string InstagramProfileUrl => $"https://www.instagram.com/{InstagramHandle}/";
    public string CampaignTitle { get; }
    public string ExpectedSlug { get; }
    public string PrizeTitle { get; }
    public string SecretCode { get; }
    public string Question { get; }
    public string VisitTaskTitle { get; }
    public string CodeTaskTitle { get; }
    public string QuestionTaskTitle { get; }
    public string InstagramTaskTitle { get; }
    public IReadOnlyList<E2EParticipant> Participants { get; }

    public TestData(string emailDomain, int participantCount = E2ESettings.DEFAULT_PARTICIPANTS, DateTime? now = null, string? randomSuffix = null)
    {
        Domain = emailDomain;
        RunId = $"{(now ?? DateTime.UtcNow):yyyyMMddHHmmss}-{randomSuffix ?? RandomChars(4)}";
        var compact = RunId.Replace("-", string.Empty);

        OrganizerName = $"Organizador E2E {RunId}";
        OrganizerEmail = $"org-{RunId}@{Domain}";
        // Meets the password policy (letters, digits, symbol, length); masked in the report.
        OrganizerPassword = $"E2e!{RandomChars(10)}9Z";
        BrandName = $"Marca E2E {RunId}";
        BrandWebsite = $"https://example.com/e2e-{RunId}";
        InstagramHandle = $"e2e{compact}";
        // Lowercase alphanumeric runId: SlugHelper turns "E2E {runId}" into "e2e-{runId}".
        CampaignTitle = $"E2E {RunId}";
        ExpectedSlug = $"e2e-{RunId}";
        PrizeTitle = $"Prêmio E2E {RunId}";
        SecretCode = $"CODE{compact[^8..].ToUpperInvariant()}";
        Question = "Qual é a sua cor favorita?";
        VisitTaskTitle = $"Visite o site {RunId}";
        CodeTaskTitle = $"Código secreto {RunId}";
        QuestionTaskTitle = $"Pergunta {RunId}";
        InstagramTaskTitle = $"Perfil no Instagram {RunId}";

        var list = new List<E2EParticipant>();
        for (var n = 1; n <= participantCount; n++)
        {
            var tasks = Combinations[(n - 1) % Combinations.Count];
            var name = $"{FirstNames[(n - 1) % FirstNames.Length]} Participante {n} {RunId}";
            list.Add(new E2EParticipant(n, name, ParticipantEmail(n), tasks, n == 2 ? 1 : null));
        }
        Participants = list;
    }

    public string ParticipantEmail(int number) => $"p{number}-{RunId}@{Domain}";

    public static int PointsOf(E2ETask tasks) =>
        (tasks.HasFlag(E2ETask.VisitPage) ? VISIT_POINTS : 0)
        + (tasks.HasFlag(E2ETask.SecretCode) ? CODE_POINTS : 0)
        + (tasks.HasFlag(E2ETask.Question) ? QUESTION_POINTS : 0)
        + (tasks.HasFlag(E2ETask.InstagramVisit) ? INSTAGRAM_POINTS : 0);

    private static string RandomChars(int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++) chars[i] = RANDOM_ALPHABET[RandomNumberGenerator.GetInt32(RANDOM_ALPHABET.Length)];
        return new string(chars);
    }

    /// <summary>
    /// A valid 64×64 PNG (solid magenta, RGBA) built in memory: the brand logo upload (JPG/PNG/GIF/WEBP
    /// detected by signature, ≤ 5 MB).
    /// </summary>
    public static byte[] CreateLogoPng(int size = 64)
    {
        var raw = new byte[size * (size * 4 + 1)];
        for (var y = 0; y < size; y++)
        {
            var row = y * (size * 4 + 1);
            raw[row] = 0; // filter: none
            for (var x = 0; x < size; x++)
            {
                var p = row + 1 + x * 4;
                raw[p] = 0xD9; raw[p + 1] = 0x1E; raw[p + 2] = 0x8C; raw[p + 3] = 0xFF;
            }
        }

        using var png = new MemoryStream();
        png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        WriteBigEndian(ihdr, 0, (uint)size);
        WriteBigEndian(ihdr, 4, (uint)size);
        ihdr[8] = 8;  // bit depth
        ihdr[9] = 6;  // color type RGBA
        WriteChunk(png, "IHDR", ihdr);
        WriteChunk(png, "IDAT", ZlibCompress(raw));
        WriteChunk(png, "IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    /// <summary>Writes the logo to a temp file (Playwright uploads from a path) and returns the path.</summary>
    public string WriteLogoFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"viralt-e2e-logo-{RunId}.png");
        File.WriteAllBytes(path, CreateLogoPng());
        return path;
    }

    private static byte[] ZlibCompress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var zlib = new System.IO.Compression.ZLibStream(output, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(data);
        return output.ToArray();
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        var length = new byte[4];
        WriteBigEndian(length, 0, (uint)data.Length);
        stream.Write(length);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        stream.Write(typeBytes);
        stream.Write(data);
        var crc = new byte[4];
        WriteBigEndian(crc, 0, Crc32(typeBytes.Concat(data).ToArray()));
        stream.Write(crc);
    }

    private static void WriteBigEndian(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return crc ^ 0xFFFFFFFFu;
    }
}
