namespace B4U.Core.Extensions
{
    public static class DirectoryInfoExtensions
    {
        /// <summary>
        /// Extension of delete recursively that will also delete empty parent folders
        /// of the provided directory.
        /// </summary>
        /// <param name="dir">The targetted directory</param>
        /// <param name="recursive"><see cref="DirectoryInfo.Delete(bool)"/></param>
        /// <param name="removeEmptyParents">If true, will traverse up parents, removing empty directories until a dir with files is found.</param>
        public static void Delete(this DirectoryInfo dir, bool recursive, bool removeEmptyParents)
        {
            if (!removeEmptyParents)
            {
                dir.Delete(recursive);
                return;
            }

            // Travel up parent folders, removing empty ones until a folder with files is found
            var currentDir = dir;
            do
            {
                var parent = currentDir.Parent;
                currentDir.Delete(recursive);

                if (parent == null)
                {
                    break;
                }

                if (!(parent.GetFiles("*", SearchOption.AllDirectories).Length == 0))
                {
                    break;
                }
                currentDir = parent;
            } while (true);
        }
    }
}