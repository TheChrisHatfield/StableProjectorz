using NUnit.Framework;
using spz;

/// <summary>
/// Download_MGR.ResolveProgress01: when Unity reports no progress (0) for a server that sent Content-Length,
/// the bar must still move from bytes received. Unknown size stays 0 (no false 100%).
/// </summary>
public sealed class DownloadProgressFallbackContractTests {

	[Test]
	public void UnityProgress_IsUsedWhenPresent() {
		Assert.That(Download_MGR.ResolveProgress01(0.5f, 0, null), Is.EqualTo(0.5f).Within(1e-6f));
	}

	[Test]
	public void ZeroUnityProgress_WithContentLength_UsesBytesReceived() {
		Assert.That(Download_MGR.ResolveProgress01(0f, 250, "1000"), Is.EqualTo(0.25f).Within(1e-6f));
	}

	[Test]
	public void ZeroUnityProgress_WithoutContentLength_StaysZero() {
		Assert.That(Download_MGR.ResolveProgress01(0f, 250, null), Is.EqualTo(0f));
		Assert.That(Download_MGR.ResolveProgress01(0f, 250, "not-a-number"), Is.EqualTo(0f));
		Assert.That(Download_MGR.ResolveProgress01(0f, 250, "0"), Is.EqualTo(0f));
	}

	[Test]
	public void BytesOverTotal_ClampsBelowOne() {
		Assert.That(Download_MGR.ResolveProgress01(0f, 2000, "1000"), Is.EqualTo(0.999f).Within(1e-6f));
	}

	[Test]
	public void AllBytesReceived_NeverReportsOne() {
		// 1.0 is reserved for "file landed on disk" (ControlNet gate). Bytes alone must not reach it.
		Assert.That(Download_MGR.ResolveProgress01(0f, 1000, "1000"), Is.LessThan(1f));
	}
}
