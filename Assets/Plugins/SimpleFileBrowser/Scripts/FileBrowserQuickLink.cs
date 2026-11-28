using UnityEngine;

namespace SimpleFileBrowser
{
	public class FileBrowserQuickLink : FileBrowserItem
	{
		public enum SidebarRole { Standard, Pin, Recent }

		#region Properties
		private string m_targetPath;
		public string TargetPath { get { return m_targetPath; } }
		public SidebarRole Role;
		#endregion

		#region Initialization Functions
		public void SetQuickLink( Sprite icon, string name, string targetPath )
		{
			SetFile( icon, name, true );

			m_targetPath = targetPath;
		}
		#endregion
	}
}