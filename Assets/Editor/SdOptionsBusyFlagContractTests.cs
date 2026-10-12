using System.IO;
using NUnit.Framework;

public sealed class SdOptionsBusyFlagContractTests {

	[Test]
	public void OptionsPollAndPost_ClearTheBusyFlagInFinally() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Options_Fetcher.cs");
		string src = File.ReadAllText(path);
		int fetch = src.IndexOf("IEnumerator FetchOptions()", System.StringComparison.Ordinal);
		int send = src.IndexOf("IEnumerator SendOptionsRequest()", System.StringComparison.Ordinal);
		Assert.That(fetch, Is.GreaterThanOrEqualTo(0));
		Assert.That(send, Is.GreaterThan(fetch));
		string fetchBody = src.Substring(fetch, send - fetch);
		int flag = fetchBody.IndexOf("_isSendingReceiving = true", System.StringComparison.Ordinal);
		int fin = fetchBody.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(flag, Is.GreaterThanOrEqualTo(0));
		Assert.That(fin, Is.GreaterThan(flag));
		Assert.That(fetchBody.Substring(fin), Does.Contain("_isSendingReceiving = false"));

		int join = src.IndexOf("static string JoinModules", System.StringComparison.Ordinal);
		string sendBody = src.Substring(send, join - send);
		Assert.That(sendBody, Does.Contain("IsPostingOptions = true"));
		int postFin = sendBody.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(postFin, Is.GreaterThan(sendBody.IndexOf("IsPostingOptions = true", System.StringComparison.Ordinal)));
		Assert.That(sendBody.Substring(postFin), Does.Contain("IsPostingOptions = false"));
		Assert.That(sendBody.Substring(postFin), Does.Contain("_isSendingReceiving = false"));
	}
}
