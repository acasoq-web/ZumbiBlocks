using System.Collections.Generic;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// A place that holds installed mods. A store or workshop becomes part of the game by adding its own source to
    /// <see cref="ModLibrary.Sources"/> and calling <see cref="ModLibrary.Reload"/> when a download ends.
    /// </summary>
    public interface IModSource
    {
        /// <summary>Folders with one mod each. Called every time the library is read again.</summary>
        IEnumerable<string> FindFolders();

        /// <summary>Number that changes when the installed files change. It has to be quick to calculate.</summary>
        long ReadStamp();
    }
}
