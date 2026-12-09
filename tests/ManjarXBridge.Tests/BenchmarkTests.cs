using System;
using System.Collections.Generic;
using System.Linq;
using ManjarXBridge.Benchmark;
using ManjarXBridge.Benchmark.PresentMon;
using Xunit;

namespace ManjarXBridge.Tests
{
    // ================= Benchmark statistics validation =================

    public class BenchmarkStatisticsTests
    {
        private static List<double> MakeFrameTimes(int count, double meanMs, double noise)
        {
            var list = new List<double>();
            for (int i = 0; i < count; i++)
            {
                var factor = 1.0 + (i % 7) / 7.0 * noise;
                list.Add(meanMs * factor);
            }
            return list;
        }

        [Fact]
        public void Compute_AverageFpsMatchesMeanFrameTime()
        {
            var stats = BenchmarkStatistics.Compute(MakeFrameTimes(1000, 50.0, 0.2));
            Assert.Equal(1000, stats.FrameCount);
            Assert.NotNull(stats.AverageFrameTimeMs);
            Assert.InRange(stats.AverageFps.Value, 15.0, 25.0); // mean 50 ms -> ~20 FPS
            Assert.InRange(stats.OnePercentLowFps.Value, 10.0, 20.0); // worst 1% are slower
            Assert.True(stats.OnePercentLowFps.Value < stats.AverageFps.Value);
            Assert.True(stats.P99FrameTimeMs.Value >= stats.AverageFrameTimeMs.Value);
        }

        [Fact]
        public void Compute_EmptyOrInvalidStaysNull()
        {
            Assert.Null(BenchmarkStatistics.Compute(new List<double>()).AverageFps);
            Assert.Null(BenchmarkStatistics.Compute(null).AverageFps);
            Assert.Null(BenchmarkStatistics.Compute(new List<double> { 0, -1, double.NaN }).AverageFps);
        }

        [Fact]
        public void OnePercentLow_IsAlwaysBelowAverage()
        {
            var stats = BenchmarkStatistics.Compute(MakeFrameTimes(5000, 80.0, 0.5));
            Assert.True(stats.OnePercentLowFps.Value < stats.AverageFps.Value);
        }
    }

    // ================= Real FPS vs generated/displayed FPS =================

    public class RealVsDisplayedFpsTests
    {
        private const string Header = "ApplicationPresentStartTime,MsBetweenAppPresent,MsBetweenPresents,MsBetweenDisplayChange,FrameType,DisplayedTime";

        private static string[] MakeCsv(string generatedFrameType)
        {
            var rows = new List<string> { Header };
            // 4 application frames at 100 ms each (10 real FPS) - rendered by the game.
            for (int i = 0; i < 4; i++)
            {
                rows.Add((1000 + i * 100) + ",100.0,100.0,NA,Application,NA");
            }
            // 8 generated frames at ~33 ms, displayed at 33 ms each (30 display FPS).
            for (int i = 0; i < 8; i++)
            {
                rows.Add((1000 + i * 33) + ",NA,33.3,33.3," + generatedFrameType + ",33.3");
            }
            return rows.ToArray();
        }

        [Fact]
        public void SplitRealAndDisplayed_KeepsThemSeparate()
        {
            var parse = PresentMonCsvParser.Parse(MakeCsv("Generated"));
            var (real, display) = BenchmarkStatistics.SplitRealAndDisplayed(parse);

            Assert.Equal(4, real.FrameCount);
            Assert.InRange(real.AverageFps.Value, 9.5, 10.5); // real: 100 ms frames -> 10 FPS

            Assert.Equal(8, display.FrameCount);
            Assert.InRange(display.AverageFps.Value, 28.0, 32.0); // displayed: ~33 ms -> ~30 FPS

            // The two numbers must never be merged or confused.
            Assert.NotEqual(real.AverageFps.Value, display.AverageFps.Value);
            Assert.True(display.AverageFps.Value > real.AverageFps.Value);
        }

        [Fact]
        public void CapturesWithoutFrameType_CountEverythingAsReal()
        {
            // Classic PresentMon captures have no FrameType semantics; every row is a
            // rendered frame and displayed FPS is only produced when display data exists.
            var rows = new List<string>
            {
                "MsBetweenPresents,MsBetweenDisplayChange",
                "16.6,16.6",
                "16.7,16.6",
                "16.6,16.7"
            };
            var parse = PresentMonCsvParser.Parse(rows);
            var (real, display) = BenchmarkStatistics.SplitRealAndDisplayed(parse);
            Assert.Equal(3, real.FrameCount);
            Assert.InRange(real.AverageFps.Value, 59.0, 61.0);
            Assert.Equal(3, display.FrameCount);
        }

        [Fact]
        public void NoDisplayInformation_DisplayFpsStaysNull()
        {
            var rows = new List<string>
            {
                "MsBetweenAppPresent",
                "33.3",
                "33.4",
                "33.2"
            };
            var parse = PresentMonCsvParser.Parse(rows);
            var (real, display) = BenchmarkStatistics.SplitRealAndDisplayed(parse);
            Assert.Equal(3, real.FrameCount);
            Assert.Null(display.AverageFps);
            Assert.Equal(0, display.FrameCount);
        }

        [Fact]
        public void Parser_MapsColumnsByHeaderName()
        {
            var parse = PresentMonCsvParser.Parse(MakeCsv("Generated"));
            Assert.Contains("MsBetweenAppPresent", parse.MappedColumns);
            Assert.Contains("FrameType", parse.MappedColumns);
            Assert.Equal(12, parse.Frames.Count);
        }

        [Fact]
        public void Parser_SkipsRowsWithoutAnyFrameTime()
        {
            var rows = new List<string>
            {
                "MsBetweenAppPresent",
                "16.6",
                "garbage",
                "16.7"
            };
            var parse = PresentMonCsvParser.Parse(rows);
            Assert.Equal(2, parse.Frames.Count);
            Assert.Equal(1, parse.SkippedRows);
        }

        [Fact]
        public void SplitCsvLine_HandlesQuotedFields()
        {
            var cells = PresentMonCsvParser.SplitCsvLine("a,\"b,c\",\"d\"\"e\",f");
            Assert.Equal(new[] { "a", "b,c", "d\"e", "f" }, cells);
        }
    }

    // ================= Benchmark profile catalog =================

    public class BenchmarkProfileTests
    {
        [Fact]
        public void Catalog_ContainsTheThreeRequiredProfiles()
        {
            var ids = BenchmarkProfileCatalog.All.Select(p => p.Id).ToList();
            Assert.Contains("720p-performance", ids);
            Assert.Contains("720p-balanced", ids);
            Assert.Contains("1080p-performance", ids);
            foreach (var profile in BenchmarkProfileCatalog.All)
            {
                Assert.True(profile.WarmupSeconds > 0, "Every profile must skip shader warm-up.");
            }
        }

        [Fact]
        public void Get_FallsBackToFirstProfile()
        {
            Assert.Equal("720p-performance", BenchmarkProfileCatalog.Get("unknown").Id);
        }
    }
}
