using System.IO;
using NUnit.Framework;

/// <summary>
/// Drag-hover raycasts threw when a result had no GameObject.
/// </summary>
public sealed class HuntLoop92ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DragHover_SkipsRaycastWithoutGameObject() {
		string src = Read("Assets", "_gm", "_Core", "UI (reusable)", "Draggable UI + Grid", "DraggableItem_UI.cs");
		Assert.That(src, Does.Contain("r.gameObject != null && r.gameObject.tag == \"IconUI_List_ScrollSensor\""));
		Assert.That(src, Does.Contain("r.gameObject != null && r.gameObject.tag == \"DraggableItemSquare\""));
	}
}
