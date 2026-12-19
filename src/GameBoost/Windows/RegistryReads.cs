using System;
using System.Security;
using Microsoft.Win32;

namespace GameBoost
{
    internal static class RegistryReads
    {
        public static RegistryKey Open(RegistryKey root,string name)
        {
            try{return root.OpenSubKey(name);}
            catch(SecurityException){return null;}
            catch(UnauthorizedAccessException){return null;}
        }
        public static string[] SubKeys(RegistryKey key)
        {
            try{return key.GetSubKeyNames();}
            catch(SecurityException){return new string[0];}
            catch(UnauthorizedAccessException){return new string[0];}
        }
    }
}
