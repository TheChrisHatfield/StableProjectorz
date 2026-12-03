module.exports = {
  version: "7.0",
  title: "StableProjectorz 2.5",
  description:
    "One Pinokio listing. Install pulls the Windows pack from Hugging Face in a single download.",
  icon: "Assets/_gm/Art/Previews/StableProjectorz-opensource-preview-wide.png",
  menu: async (kernel, info) => {
    if (info.running("install.js")) {
      return [{ default: true, icon: "fa-solid fa-terminal", text: "Installing", href: "install.js" }]
    }
    if (info.running("start.js")) {
      return [{ default: true, icon: "fa-solid fa-terminal", text: "Running", href: "start.js" }]
    }
    if (info.running("update.js")) {
      return [{ default: true, icon: "fa-solid fa-terminal", text: "Updating", href: "update.js" }]
    }
    if (info.running("reset.js")) {
      return [{ default: true, icon: "fa-solid fa-terminal", text: "Resetting", href: "reset.js" }]
    }

    if (info.exists("installer/StableProjectorz-Win64-Setup.exe")) {
      return [
        { default: true, icon: "fa-solid fa-play", text: "Start", href: "start.js" },
        { icon: "fa-solid fa-rotate", text: "Update", href: "update.js" },
        { icon: "fa-solid fa-rotate-left", text: "Reset", href: "reset.js" },
      ]
    }

    return [{ default: true, icon: "fa-solid fa-plug", text: "Install", href: "install.js" }]
  },
}
