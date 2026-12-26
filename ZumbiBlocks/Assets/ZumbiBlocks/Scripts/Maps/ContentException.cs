using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Maps
{
    /// <summary>
    /// Something in a file of a player or of a mod is not valid. Carries a text key, so that the reason is shown in the
    /// language of the game.
    /// </summary>
    public class ContentException : Exception
    {
        readonly string key, place;
        readonly object[] arguments;

        /// <summary>Reason in the current language, with the file and the line when they are known.</summary>
        public override string Message => place.Length > 0 ? $"{place}: {Texts.Get(key, arguments)}" : Texts.Get(key, arguments);

        public string TextKey => key;

        public ContentException(string key, params object[] arguments) : this("", key, arguments) { }

        ContentException(string place, string key, object[] arguments) =>
            (this.place, this.key, this.arguments) = (place, key, arguments);

        public static ContentException In(string file, string key, params object[] arguments) => new(file, key, arguments);

        public static ContentException At(string file, JToken token, string key, params object[] arguments)
        {
            var line = token is IJsonLineInfo info && info.HasLineInfo() ? info.LineNumber : 0;
            return new ContentException(line > 0 ? $"{file} ({line})" : file, key, arguments);
        }
    }
}
