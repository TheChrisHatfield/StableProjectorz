using System;
using System.Runtime.InteropServices;

// NeuMatEx_REV T9 NVML probe for NeuMatExVramSample (R8 / R60 / R102).
//
// nvmlDeviceGetMemoryInfo reports device-wide used VRAM (all processes on the GPU), which is the R60 meaning.
// DXGI QueryVideoMemoryInfo is per-process budget and is deliberately not used here.
// Device index 0 (GPU0 per repo ops notes). Bytes only; no GB literals; no invented values.
// Only a successful NVML read returns true. Missing driver or any error returns false with a reason.

namespace spz.NeuMatEx {

public sealed class NeuMatExVramProbeNvml : INeuMatExVramProbe {
	public const uint DeviceIndex = 0;
	public const int NvmlSuccess = 0;

	public string Name => "nvml";
	public bool DeviceWide => true;

	public bool TryReadUsedBytes(out long usedBytes, out string error) {
		usedBytes = 0;
		error = null;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
		try {
			int rc = NvmlNative.nvmlInit_v2();
			if (rc != NvmlSuccess) {
				error = "nvmlInit_v2 rc=" + rc;
				return false;
			}
			try {
				rc = NvmlNative.nvmlDeviceGetHandleByIndex_v2(DeviceIndex, out IntPtr device);
				if (rc != NvmlSuccess) {
					error = "nvmlDeviceGetHandleByIndex_v2 rc=" + rc;
					return false;
				}
				rc = NvmlNative.nvmlDeviceGetMemoryInfo(device, out NvmlMemory mem);
				return TryDecode(rc, mem.used, mem.total, out usedBytes, out error);
			} finally {
				NvmlNative.nvmlShutdown();
			}
		} catch (DllNotFoundException) {
			error = "nvml.dll not found (NVIDIA driver missing)";
			return false;
		} catch (EntryPointNotFoundException e) {
			error = "nvml entry point missing: " + e.Message;
			return false;
		} catch (Exception e) {
			error = "nvml read failed: " + e.Message;
			return false;
		}
#else
		error = "nvml probe is Windows-only";
		return false;
#endif
	}

	/// <summary>Pure decode of an NVML memory read. Used by tests; never fabricates a value.</summary>
	public static bool TryDecode(int rc, ulong usedRaw, ulong totalRaw, out long usedBytes, out string error) {
		usedBytes = 0;
		error = null;
		if (rc != NvmlSuccess) {
			error = "nvmlDeviceGetMemoryInfo rc=" + rc;
			return false;
		}
		if (totalRaw == 0) {
			error = "nvml reported zero total memory; sample rejected";
			return false;
		}
		if (usedRaw > totalRaw) {
			error = "nvml used > total; sample rejected";
			return false;
		}
		if (usedRaw > (ulong)long.MaxValue) {
			error = "nvml used exceeds long range; sample rejected";
			return false;
		}
		usedBytes = (long)usedRaw;
		return true;
	}

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
	[StructLayout(LayoutKind.Sequential)]
	public struct NvmlMemory {
		public ulong total;
		public ulong free;
		public ulong used;
	}

	static class NvmlNative {
		[DllImport("nvml", EntryPoint = "nvmlInit_v2")]
		public static extern int nvmlInit_v2();

		[DllImport("nvml", EntryPoint = "nvmlShutdown")]
		public static extern int nvmlShutdown();

		[DllImport("nvml", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")]
		public static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);

		[DllImport("nvml", EntryPoint = "nvmlDeviceGetMemoryInfo")]
		public static extern int nvmlDeviceGetMemoryInfo(IntPtr device, out NvmlMemory memory);
	}
#endif
}
}
