using System;

namespace B4U.Core.Extensions
{
    public static class LongExtensions
    {


        public static string BytesToString(this long? bytes)
        {
            if (null == bytes)
            {
                return "Unknown";
            }
            return BytesToString((long)bytes);
        }
        
        /// <summary>
        /// Converts a long representing a number of bytes into a formatted string
        /// containing a size stuffix.
        /// </summary>
        /// <param name="bytes">The number of bytes.</param>
        /// <returns>A formatted string representing the size.</returns>
        public static string BytesToString(this long bytes)
        {
            string[] Suffix = { "B", "KB", "MB", "GB", "TB" };
            int i;
            long currentBytes = (long)bytes;
            double dblSByte = (double)currentBytes;
            for (i = 0; i < Suffix.Length && currentBytes >= 1024; i++, currentBytes /= 1024)
            {
                dblSByte = currentBytes / 1024.0;
            }

            return string.Format("{0:0.##} {1}", dblSByte, Suffix[i]);
        }

        public static string MillisToString(this long ms)
        {
            if (0 >= ms)
            {
                return "0";
            }

            TimeSpan t;
            try
            {
                t = TimeSpan.FromMilliseconds((double)ms);
            }
            catch (Exception)
            {
                return "0";
            }

            if (t.Hours > 0) return $"{t.Hours} hours {t.Minutes} mins";
            else if (t.Minutes > 0) return $"{t.Minutes} mins";
            else if (t.Seconds > 0) return $"{t.Seconds} secs";
            else return $"{t.Milliseconds} millis";
        }
    }
}
