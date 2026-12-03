module.exports = {
  daemon: true,
  run: [
    {
      when: "{{exists('C:\\\\Program Files\\\\StableProjectorz\\\\StableProjectorz.exe')}}",
      method: "shell.run",
      params: {
        message:
          '"C:\\Program Files\\StableProjectorz\\StableProjectorz.exe"',
      },
    },
    {
      when: "{{!exists('C:\\\\Program Files\\\\StableProjectorz\\\\StableProjectorz.exe')}}",
      method: "shell.run",
      params: {
        path: "installer",
        message: "StableProjectorz-Win64-Setup.exe",
      },
    },
  ],
}
