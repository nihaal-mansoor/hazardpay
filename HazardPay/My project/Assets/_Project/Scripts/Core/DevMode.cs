using System;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Who may use the test features (the F9 menu and the F5-F8 and F10 test keys): the editor, or a build started with
    /// <c>-dev</c> (Play-dev.bat). A build started any other way has none of them.
    /// </summary>
    public static class DevMode
    {
        /// <summary>The game was started with <c>-dev</c>.</summary>
        public static readonly bool Flag = Array.IndexOf(Environment.GetCommandLineArgs(), "-dev") >= 0;

        public static bool Enabled => Application.isEditor || Flag;
    }
}
