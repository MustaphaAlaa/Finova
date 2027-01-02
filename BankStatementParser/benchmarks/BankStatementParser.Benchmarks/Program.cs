
using System.Globalization;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BankStatementParser;
using BankStatementParser.Models;

var config = ManualConfig.Create(DefaultConfig.Instance);

config.AddJob(
    Job.Default
        .WithLaunchCount(3)
        .WithWarmupCount(5)
        .WithIterationCount(15));

BenchmarkRunner.Run<StatementParserBenchmarks>(config);

[MemoryDiagnoser]
public class StatementParserBenchmarks
{
    [Params(1, 120, 1000, 10000)] public int TransactionCount { get; set; }

    private StatementParser _acmeParser = null!;
    private StatementParser _payTechParser = null!;

    private string _acmeStatement = null!;
    private string _payTechStatement = null!;

    [GlobalSetup]
    public void Setup()
    {
        _acmeParser = new StatementParser(Bank.Acme);
        _payTechParser = new StatementParser(Bank.PayTech);

        var acmeLines = new string[TransactionCount];
        var payTechLines = new string[TransactionCount];

        for (var i = 0; i < TransactionCount; i++)
        {
            var amount = (100 + i * 13 % 9_900)
                .ToString("0.00", CultureInfo.InvariantCulture)
                .Replace('.', ',');

            var day = i % 28 + 1;
            var date = $"202601{day:00}";
            var reference = $"payment-{20260101 + i:D8}";

            acmeLines[i] = $"{amount}//{reference}//{date}";

            payTechLines[i] =
                $"{date}{amount}#{reference}#channel/card/type/purchase";
        }

        _acmeStatement = string.Join('\n', acmeLines);
        _payTechStatement = string.Join('\n', payTechLines);
    }

    [Benchmark(Baseline = true)]
    public TransactionParseResult Acme()
        => _acmeParser.Parse(_acmeStatement, Currency.EGP);

    [Benchmark]
    public TransactionParseResult PayTech()
        => _payTechParser.Parse(_payTechStatement, Currency.EGP);
}
