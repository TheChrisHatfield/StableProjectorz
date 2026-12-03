using System;
using NUnit.Framework;
using SimpleFileBrowser;

public sealed class FileBrowserExplorerColumnsTests
{
	[Test]
	public void TypeLabel_MatchesExplorerWording()
	{
		Assert.That( FileBrowserExplorerDetails.TypeLabel( true, null ), Is.EqualTo( "File folder" ) );
		Assert.That( FileBrowserExplorerDetails.TypeLabel( false, ".spz" ), Is.EqualTo( "SPZ File" ) );
		Assert.That( FileBrowserExplorerDetails.TypeLabel( false, "" ), Is.EqualTo( "File" ) );
	}

	[Test]
	public void SizeLabel_BlanksFoldersAndRoundsUpToKb()
	{
		Assert.That( FileBrowserExplorerDetails.SizeLabel( true, 99999L ), Is.EqualTo( "" ) );
		Assert.That( FileBrowserExplorerDetails.SizeLabel( false, -1L ), Is.EqualTo( "" ) );
		Assert.That( FileBrowserExplorerDetails.SizeLabel( false, 0L ), Is.EqualTo( "0 KB" ) );
		Assert.That( FileBrowserExplorerDetails.SizeLabel( false, 1L ), Is.EqualTo( "1 KB" ) );
		Assert.That( FileBrowserExplorerDetails.SizeLabel( false, 1536L ), Is.EqualTo( "2 KB" ) );
	}

	[Test]
	public void DateLabel_UsesExplorerMonthDayYear()
	{
		var local = new DateTime( 2026, 9, 26, 4, 24, 0, DateTimeKind.Local );
		string label = FileBrowserExplorerDetails.DateLabel( local.Ticks );
		Assert.That( label, Does.Contain( "9/26/2026" ) );
		Assert.That( label, Does.Contain( "4:24" ) );
		Assert.That( FileBrowserExplorerDetails.DateLabel( 0L ), Is.EqualTo( "" ) );
	}

	[Test]
	public void Compare_KeepsFoldersFirstThenSortsByColumn()
	{
		var folderLate = new FileSystemEntry( "a", "Zed", "", true, -1L, new DateTime( 2026, 1, 2 ).Ticks );
		var folderEarly = new FileSystemEntry( "b", "Alpha", "", true, -1L, new DateTime( 2026, 1, 1 ).Ticks );
		var file = new FileSystemEntry( "c", "Aaa", ".png", false, 10L, new DateTime( 2026, 6, 1 ).Ticks );

		Assert.That( FileBrowserExplorerDetails.Compare( folderLate, file, FileBrowserExplorerDetails.ColumnName, true ), Is.LessThan( 0 ) );
		Assert.That( FileBrowserExplorerDetails.Compare( folderEarly, folderLate, FileBrowserExplorerDetails.ColumnName, true ), Is.LessThan( 0 ) );
		Assert.That( FileBrowserExplorerDetails.Compare( folderEarly, folderLate, FileBrowserExplorerDetails.ColumnDate, false ), Is.GreaterThan( 0 ) );
	}
}
