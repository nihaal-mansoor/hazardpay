using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Installs packages from the bridge without blocking the editor: `exec ...PackageTools.Add com.unity.x`,
    /// then poll `exec ...PackageTools.Poll` until it reports done.
    /// </summary>
    public static class PackageTools
    {
        private static AddRequest current;

        public static string Add(string id)
        {
            if (current != null && !current.IsCompleted) return "busy with another request";
            current = Client.Add(id);
            return "started: " + id;
        }

        public static string Poll()
        {
            if (current == null) return "nothing requested";
            if (!current.IsCompleted) return "in progress";
            return current.Status == StatusCode.Success
                ? $"done: {current.Result.name} {current.Result.version}"
                : $"failed: {current.Error?.message}";
        }
    }
}
