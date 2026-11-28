return "playing=" + UnityEngine.Application.isPlaying
    + " cams=" + UnityEngine.Object.FindObjectsByType<UnityEngine.Camera>(UnityEngine.FindObjectsSortMode.None).Length
    + " scenes=" + UnityEngine.SceneManagement.SceneManager.sceneCount;
