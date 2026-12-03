module.exports = {
  version: "7.0",
  title: "StableProjectorz 2.5",
  description:
    "Downloads the Windows installer shards from Hugging Face, then runs StableProjectorz-Win64-Setup.exe.",
  icon: "Assets/_gm/Art/Previews/StableProjectorz-opensource-preview-wide.png",
  menu: async (kernel, info) => {
    const installing = info.running("install.js")
    const updating = info.running("update.js")
    const resetting = info.running("reset.js")
    const starting = info.running("start.js")
    const downloaded = info.exists("installer/StableProjectorz-Win64-Setup.exe")

    if (installing) {
      return [{ default: true, icon: "fa-solid fa-terminal", text: "Installing", href: "install.js" }]
    }
    if (updating) {
      return [{ default: true, icon: "fa-solid fa-terminal", text: "Updating", href: "update.js" }]
    }
    if (resetting) {
      return [{ default: true, icon: "fa-solid fa-terminal", text: "Resetting", href: "reset.js" }]
    }
    if (starting) {
      return [{ default: true, icon: "fa-solid fa-terminal", text: "Running", href: "start.js" }]
    }

    if (downloaded) {
      return [
        { default: true, icon: "fa-solid fa-play", text: "Start", href: "start.js" },
        { icon: "fa-solid fa-plug", text: "Install / Run Setup", href: "install.js" },
        { icon: "fa-solid fa-rotate", text: "Update", href: "update.js" },
        { icon: "fa-solid fa-rotate-left", text: "Reset download", href: "reset.js" },
      ]
    }

    return [{ default: true, icon: "fa-solid fa-plug", text: "Install", href: "install.js" }]
  },
}
