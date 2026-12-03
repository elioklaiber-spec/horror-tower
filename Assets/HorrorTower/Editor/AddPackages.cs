using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace HorrorTower.EditorTools
{
    public static class AddPackages
    {
        public static void Run()
        {
            var req = Client.AddAndRemove(new[] { "com.unity.netcode.gameobjects", "com.unity.services.multiplayer" });
            while (!req.IsCompleted) System.Threading.Thread.Sleep(200);
            if (req.Status == StatusCode.Success)
            {
                foreach (var p in req.Result) Debug.Log("PKG " + p.name + " " + p.version);
            }
            else Debug.LogError("PKG FAIL " + req.Error?.message);
        }
    }
}
