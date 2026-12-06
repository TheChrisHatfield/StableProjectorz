using NUnit.Framework;
using spz.NeuMatEx;

public sealed class NeuMatExPaintBindContractTests {

	static NeuMatExPaintStackSnapshot Stack() {
		return new NeuMatExPaintStackSnapshot {
			LayerCount = 2,
			ContentSample = "content-hash-aa",
			UndoDepth = 4,
			PaintWidth = 1024,
			PaintHeight = 1024,
			PaintSlices = 1
		};
	}

	[Test]
	public void Bind_PreservesStackContentAndUndo() {
		NeuMatExPaintBindResult r = NeuMatExPaintBind.Run(new NeuMatExPaintBindJob {
			Before = Stack(),
			PackageJson = "{\"schema\":\"neumatex.material.slice.v0\"}"
		});
		Assert.That(r.Ok, Is.True, r.Error);
		// Loop 20 (b9): the bind does not happen in this code, so it must not be reported as bound.
		Assert.That(r.BoundToMaterialSlot, Is.False);
		Assert.That(r.Stage, Is.EqualTo("snapshot_validated_no_bind"));
		Assert.That(r.StructureChangedFired, Is.False);
		Assert.That(r.UndoCleared, Is.False);
		Assert.That(r.After.LayerCount, Is.EqualTo(2));
		Assert.That(r.After.ContentSample, Is.EqualTo("content-hash-aa"));
		Assert.That(r.After.UndoDepth, Is.EqualTo(4));
	}

	[Test]
	public void Bind_StructureChanged_FailsClosed() {
		NeuMatExPaintBindResult r = NeuMatExPaintBind.Run(new NeuMatExPaintBindJob {
			Before = Stack(),
			FireStructureChangedOnBind = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("OnLayerStackStructureChanged"));
	}

	[Test]
	public void Bind_SkipCompositeWithStack_FailsClosed() {
		NeuMatExPaintBindResult r = NeuMatExPaintBind.Run(new NeuMatExPaintBindJob {
			Before = Stack(),
			SkipCompositeOntoAccumulation = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("composite"));
	}

	[Test]
	public void Bind_ResolutionChange_FailsClosed() {
		NeuMatExPaintBindResult r = NeuMatExPaintBind.Run(new NeuMatExPaintBindJob {
			Before = Stack(),
			ChangePaintResolution = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("resolution"));
	}

	[Test]
	public void Bind_SilentAppDataDump_FailsClosed() {
		NeuMatExPaintBindResult r = NeuMatExPaintBind.Run(new NeuMatExPaintBindJob {
			Before = Stack(),
			WriteSilentAppDataDump = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("AppData"));
	}
}
