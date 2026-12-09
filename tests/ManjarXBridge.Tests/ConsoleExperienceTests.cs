using System;
using System.Collections.Generic;
using ManjarXBridge.Core.Input;
using Xunit;

namespace ManjarXBridge.Tests
{
    // ================= Controller input mapping (v0.3.0 Part 4) =================

    public class ControllerMapperTests
    {
        private static XInputStateRaw State(int packet, ushort buttons, short lx = 0, short ly = 0)
        {
            return new XInputStateRaw
            {
                PacketNumber = packet,
                WButtons = buttons,
                ThumbLX = lx,
                ThumbLY = ly
            };
        }

        [Fact]
        public void Dpad_Edge_Produces_Single_Direction()
        {
            var mapper = new ControllerInputMapper();
            var t = DateTime.UtcNow;
            var first = mapper.Update(State(1, ControllerInputMapper.DPadRight), t);
            Assert.Contains(ControllerAction.Right, first);

            // Same held buttons in a new packet: no duplicate edge.
            var second = mapper.Update(State(2, ControllerInputMapper.DPadRight), t.AddMilliseconds(10));
            Assert.DoesNotContain(ControllerAction.Right, second);
        }

        [Fact]
        public void Dpad_Hold_Repeats_After_Delay_At_Rate()
        {
            var mapper = new ControllerInputMapper { RepeatDelayMs = 350, RepeatRateMs = 170 };
            var t = DateTime.UtcNow;
            mapper.Update(State(1, ControllerInputMapper.DPadDown), t);

            var duringDelay = mapper.Update(State(1, ControllerInputMapper.DPadDown), t.AddMilliseconds(200));
            Assert.DoesNotContain(ControllerAction.Down, duringDelay);

            var atRepeat = mapper.Update(State(1, ControllerInputMapper.DPadDown), t.AddMilliseconds(360));
            Assert.Contains(ControllerAction.Down, atRepeat);

            var atRate = mapper.Update(State(1, ControllerInputMapper.DPadDown), t.AddMilliseconds(540));
            Assert.Contains(ControllerAction.Down, atRate);
        }

        [Fact]
        public void Face_Buttons_Map_To_Console_Actions()
        {
            var mapper = new ControllerInputMapper();
            var t = DateTime.UtcNow;

            var a = mapper.Update(State(1, ControllerInputMapper.A), t);
            Assert.Contains(ControllerAction.Select, a);

            var b = mapper.Update(State(2, ControllerInputMapper.B), t);
            Assert.Contains(ControllerAction.Back, b);

            var x = mapper.Update(State(3, ControllerInputMapper.X), t);
            Assert.Contains(ControllerAction.ContextAction, x);

            var y = mapper.Update(State(4, ControllerInputMapper.Y), t);
            Assert.Contains(ControllerAction.QuickSettings, y);

            var start = mapper.Update(State(5, ControllerInputMapper.Start), t);
            Assert.Contains(ControllerAction.ControlCenter, start);

            var back = mapper.Update(State(6, ControllerInputMapper.Back), t);
            Assert.Contains(ControllerAction.Back, back);
        }

        [Fact]
        public void Stick_Direction_Uses_Deadzone_And_Dominance()
        {
            Assert.Equal(ControllerAction.None, ControllerInputMapper.StickDirection(500, 0));
            Assert.Equal(ControllerAction.None, ControllerInputMapper.StickDirection(0, 0));
            Assert.Equal(ControllerAction.Right, ControllerInputMapper.StickDirection(20000, 0));
            Assert.Equal(ControllerAction.Left, ControllerInputMapper.StickDirection(-20000, 0));
            Assert.Equal(ControllerAction.Up, ControllerInputMapper.StickDirection(0, -20000));
            Assert.Equal(ControllerAction.Down, ControllerInputMapper.StickDirection(0, 20000));
            // Dominant axis wins: horizontal dominates a smaller vertical component.
            Assert.Equal(ControllerAction.Right, ControllerInputMapper.StickDirection(20000, 3000));
        }

        [Fact]
        public void Stick_Emits_One_Edge_Then_Repeats_After_Delay()
        {
            var mapper = new ControllerInputMapper { RepeatDelayMs = 350, RepeatRateMs = 170 };
            var t = DateTime.UtcNow;

            var first = mapper.Update(State(1, 0, lx: 22000, ly: 0), t);
            Assert.Contains(ControllerAction.Right, first);
            var count = first.FindAll(a => a == ControllerAction.Right).Count;
            Assert.Equal(1, count);

            // Same packet number: only repeats, no re-edge.
            var held = mapper.Update(State(1, 0, lx: 22000, ly: 0), t.AddMilliseconds(100));
            Assert.DoesNotContain(ControllerAction.Right, held);

            var repeated = mapper.Update(State(1, 0, lx: 22000, ly: 0), t.AddMilliseconds(400));
            Assert.Contains(ControllerAction.Right, repeated);
        }

        [Fact]
        public void Reset_Clears_Hold_State()
        {
            var mapper = new ControllerInputMapper();
            var t = DateTime.UtcNow;
            mapper.Update(State(1, ControllerInputMapper.DPadRight), t);
            mapper.Reset();
            var after = mapper.Update(State(2, ControllerInputMapper.DPadRight), t.AddMilliseconds(10));
            // After reset the press is treated as a fresh edge.
            Assert.Contains(ControllerAction.Right, after);
        }

        [Fact]
        public void First_Frame_With_Buttons_Does_Not_Treat_Them_As_Released()
        {
            var mapper = new ControllerInputMapper();
            var t = DateTime.UtcNow;
            // A controller already reporting held buttons on the first frame (e.g.
            // connection while the user holds a direction) must emit its actions once.
            var actions = mapper.Update(State(1, ControllerInputMapper.A | ControllerInputMapper.DPadUp), t);
            Assert.Contains(ControllerAction.Select, actions);
            Assert.Contains(ControllerAction.Up, actions);
        }
    }

    // ================= Runtime capability matrix (v0.3.0 Part 6) =================

    public class RuntimeCapabilityMatrixTests
    {
        [Fact]
        public void Larp_Is_Blocked_On_Polaris_With_Honest_Reason()
        {
            var result = ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.Evaluate(
                ManjarXBridge.GtaSupport.Runtime.RuntimeKind.Larp,
                ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdPolaris,
                "1.2.4-amd", true);

            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.RuntimeVerdict.Blocked, result.Verdict);
            Assert.False(result.IsLaunchAllowed);
            Assert.Contains(result.Reasons, r => r.Contains("mesh shaders"));
            Assert.Contains(result.Reasons, r => r.Contains("#417"));
        }

        [Fact]
        public void Larp_Is_Blocked_On_Vega_Rdna1_And_Gtx10()
        {
            foreach (var gpu in new[]
            {
                ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdVegaOrRdna1,
                ManjarXBridge.GtaSupport.Runtime.GpuGeneration.NvidiaPreTuring
            })
            {
                var result = ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.Evaluate(
                    ManjarXBridge.GtaSupport.Runtime.RuntimeKind.Larp, gpu, "1.3.0", true);
                Assert.Equal(ManjarXBridge.GtaSupport.Runtime.RuntimeVerdict.Blocked, result.Verdict);
                Assert.False(result.IsLaunchAllowed);
            }
        }

        [Fact]
        public void Larp_Is_Allowed_On_Generations_With_Hardware_Mesh_Shaders()
        {
            foreach (var gpu in new[]
            {
                ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdRdna2Plus,
                ManjarXBridge.GtaSupport.Runtime.GpuGeneration.NvidiaTuringPlus
            })
            {
                var result = ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.Evaluate(
                    ManjarXBridge.GtaSupport.Runtime.RuntimeKind.Larp, gpu, "1.3.0", true);
                Assert.Equal(ManjarXBridge.GtaSupport.Runtime.RuntimeVerdict.Supported, result.Verdict);
                Assert.True(result.IsLaunchAllowed);
            }
        }

        [Fact]
        public void OldWolf_Is_Experimental_Allowed_On_Polaris()
        {
            var result = ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.Evaluate(
                ManjarXBridge.GtaSupport.Runtime.RuntimeKind.OldWolf,
                ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdPolaris, "0.3.4", true);

            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.RuntimeVerdict.Experimental, result.Verdict);
            Assert.True(result.IsLaunchAllowed);
            Assert.Contains(result.Reasons, r => r.Contains("RX 580 8 GB"));
        }

        [Fact]
        public void No_Runtime_Is_Blocked()
        {
            var result = ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.Evaluate(
                ManjarXBridge.GtaSupport.Runtime.RuntimeKind.None,
                ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdPolaris, null, true);
            Assert.False(result.IsLaunchAllowed);
        }

        [Fact]
        public void Unsupported_OS_Blocks_Everything()
        {
            foreach (var runtime in new[]
            {
                ManjarXBridge.GtaSupport.Runtime.RuntimeKind.OldWolf,
                ManjarXBridge.GtaSupport.Runtime.RuntimeKind.Larp
            })
            {
                var result = ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.Evaluate(
                    runtime, ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdPolaris, "1.0", false);
                Assert.Equal(ManjarXBridge.GtaSupport.Runtime.RuntimeVerdict.Blocked, result.Verdict);
                Assert.False(result.IsLaunchAllowed);
            }
        }

        [Fact]
        public void Gpu_Classification_Matches_Documented_Generations()
        {
            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdPolaris,
                ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.ClassifyGpu(true, false, "AMD Radeon RX 580"));
            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdVegaOrRdna1,
                ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.ClassifyGpu(false, false, "AMD Radeon RX 5700 XT"));
            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdVegaOrRdna1,
                ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.ClassifyGpu(false, false, "AMD Radeon RX Vega 64"));
            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdRdna2Plus,
                ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.ClassifyGpu(false, false, "AMD Radeon RX 9070 XT"));
            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.GpuGeneration.AmdRdna2Plus,
                ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.ClassifyGpu(false, false, "AMD Radeon RX 6800"));
            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.GpuGeneration.NvidiaTuringPlus,
                ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.ClassifyGpu(false, false, "NVIDIA GeForce RTX 3070"));
            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.GpuGeneration.NvidiaPreTuring,
                ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.ClassifyGpu(false, false, "NVIDIA GeForce GTX 1080 Ti"));
            Assert.Equal(ManjarXBridge.GtaSupport.Runtime.GpuGeneration.Unknown,
                ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.ClassifyGpu(false, false, "Generic Adapter"));
        }

        [Fact]
        public void Compute_Fallback_Status_Is_Honest()
        {
            Assert.Contains("Not implemented", ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.LarpComputeFallbackStatus);
            Assert.Contains("#417", ManjarXBridge.GtaSupport.Runtime.RuntimeCapabilityMatrix.LarpComputeFallbackStatus);
        }
    }

    // ================= Memory health indicator (v0.3.0 Part 8) =================

    public class MemoryHealthIndicatorTests
    {
        private static ManjarXBridge.GtaSupport.Memory.MemoryFacts Facts(long total, long free, bool withPageFile = true)
        {
            return new ManjarXBridge.GtaSupport.Memory.MemoryFacts
            {
                KernelStatus = new ManjarXBridge.Core.Helpers.NativeMemoryStatus.MemoryStatus
                {
                    IsValid = true,
                    TotalPhysBytes = total,
                    AvailPhysBytes = free
                },
                PageFiles = withPageFile
                    ? new List<ManjarXBridge.GtaSupport.Memory.PageFileInfo> { new ManjarXBridge.GtaSupport.Memory.PageFileInfo() }
                    : new List<ManjarXBridge.GtaSupport.Memory.PageFileInfo>()
            };
        }

        private const long Gb = 1024L * 1024 * 1024;

        [Fact]
        public void Healthy_With_32GB_And_Headroom()
        {
            var verdict = ManjarXBridge.GtaSupport.Memory.MemoryHealthIndicator.Evaluate(Facts(32 * Gb, 20 * Gb));
            Assert.Equal(ManjarXBridge.GtaSupport.Memory.MemoryHealthLevel.Healthy, verdict.Level);
        }

        [Fact]
        public void Critical_With_Tiny_Free_Memory()
        {
            var verdict = ManjarXBridge.GtaSupport.Memory.MemoryHealthIndicator.Evaluate(Facts(32 * Gb, 2 * Gb));
            Assert.Equal(ManjarXBridge.GtaSupport.Memory.MemoryHealthLevel.Critical, verdict.Level);
        }

        [Fact]
        public void Caution_With_16GB_Physical()
        {
            var verdict = ManjarXBridge.GtaSupport.Memory.MemoryHealthIndicator.Evaluate(Facts(16 * Gb, 10 * Gb));
            Assert.Equal(ManjarXBridge.GtaSupport.Memory.MemoryHealthLevel.Caution, verdict.Level);
            Assert.Contains(verdict.Reasons, r => r.Contains("32 GB") || r.Contains("20-23 GB"));
        }

        [Fact]
        public void Caution_When_No_Page_File_On_Small_System()
        {
            var verdict = ManjarXBridge.GtaSupport.Memory.MemoryHealthIndicator.Evaluate(Facts(16 * Gb, 12 * Gb, withPageFile: false));
            Assert.Equal(ManjarXBridge.GtaSupport.Memory.MemoryHealthLevel.Caution, verdict.Level);
        }

        [Fact]
        public void Unknown_Kernel_Status_Is_Caution_Not_Invented()
        {
            var verdict = ManjarXBridge.GtaSupport.Memory.MemoryHealthIndicator.Evaluate(new ManjarXBridge.GtaSupport.Memory.MemoryFacts());
            Assert.Equal(ManjarXBridge.GtaSupport.Memory.MemoryHealthLevel.Caution, verdict.Level);
            Assert.Equal("Memory unknown", verdict.Title);
        }
    }
}
