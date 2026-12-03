module.exports = {
  run: [
    {
      method: "shell.run",
      params: {
        message: "git pull",
      },
    },
    {
      method: "hf.download",
      params: {
        _: ["ChristopherCandide/stableprojectorz_2_5"],
        "local-dir": "installer",
      },
    },
  ],
}
