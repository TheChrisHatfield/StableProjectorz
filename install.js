module.exports = {
  run: [
    {
      method: "hf.download",
      params: {
        _: ["ChristopherCandide/stableprojectorz_2_5"],
        "local-dir": "installer",
      },
    },
    {
      method: "shell.run",
      params: {
        path: "installer",
        message: "StableProjectorz-Win64-Setup.exe",
      },
    },
  ],
}
