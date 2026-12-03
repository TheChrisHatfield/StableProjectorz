using System;
using System.Globalization;

namespace SimpleFileBrowser
{
	/// <summary>
	/// Windows Explorer details-view labels and sort for the file list
	/// (Name, Date modified, Type, Size).
	/// </summary>
	public static class FileBrowserExplorerDetails
	{
		public const int ColumnName = 0;
		public const int ColumnDate = 1;
		public const int ColumnType = 2;
		public const int ColumnSize = 3;

		public static string TypeLabel( bool isDirectory, string extension )
		{
			if( isDirectory )
				return "File folder";

			if( string.IsNullOrEmpty( extension ) )
				return "File";

			string ext = extension.TrimStart( '.' );
			if( ext.Length == 0 )
				return "File";

			return ext.ToUpperInvariant() + " File";
		}

		public static string DateLabel( long lastWriteTimeTicks )
		{
			if( lastWriteTimeTicks <= 0L )
				return string.Empty;

			DateTime local = new DateTime( lastWriteTimeTicks, DateTimeKind.Local );
			return local.ToString( "M/d/yyyy h:mm tt", CultureInfo.CurrentCulture );
		}

		public static string SizeLabel( bool isDirectory, long sizeBytes )
		{
			if( isDirectory || sizeBytes < 0L )
				return string.Empty;

			if( sizeBytes < 1024L )
				return sizeBytes == 0L ? "0 KB" : "1 KB";

			const long kb = 1024L;
			const long mb = kb * 1024L;
			const long gb = mb * 1024L;
			if( sizeBytes < mb )
				return ( ( sizeBytes + kb - 1L ) / kb ).ToString( "N0", CultureInfo.CurrentCulture ) + " KB";
			if( sizeBytes < gb )
				return ( sizeBytes / (double) mb ).ToString( "0.0", CultureInfo.CurrentCulture ) + " MB";

			return ( sizeBytes / (double) gb ).ToString( "0.0", CultureInfo.CurrentCulture ) + " GB";
		}

		/// <summary>
		/// Folders stay above files. Within each group, sort by the active column.
		/// </summary>
		public static int Compare( in FileSystemEntry a, in FileSystemEntry b, int column, bool ascending )
		{
			if( a.IsDirectory != b.IsDirectory )
				return a.IsDirectory ? -1 : 1;

			int sign = ascending ? 1 : -1;
			int cmp;
			switch( column )
			{
				case ColumnDate:
					cmp = a.LastWriteTimeTicks.CompareTo( b.LastWriteTimeTicks );
					break;
				case ColumnType:
					cmp = string.Compare( TypeLabel( a.IsDirectory, a.Extension ), TypeLabel( b.IsDirectory, b.Extension ), StringComparison.OrdinalIgnoreCase );
					break;
				case ColumnSize:
					long sizeA = a.IsDirectory ? -1L : a.SizeBytes;
					long sizeB = b.IsDirectory ? -1L : b.SizeBytes;
					cmp = sizeA.CompareTo( sizeB );
					break;
				default:
					cmp = string.Compare( a.Name, b.Name, StringComparison.OrdinalIgnoreCase );
					break;
			}

			if( cmp == 0 )
				cmp = string.Compare( a.Name, b.Name, StringComparison.OrdinalIgnoreCase );

			return cmp * sign;
		}
	}
}
