using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("ZumbiBlocks.Mods")]
[assembly: InternalsVisibleTo("ZumbiBlocks.Gameplay")]
[assembly: InternalsVisibleTo("ZumbiBlocks.Editor")]
[assembly: InternalsVisibleTo("ZumbiBlocks.Tests.EditMode")]
[assembly: InternalsVisibleTo("ZumbiBlocks.Tests.PlayMode")]
#if UNITY_EDITOR
[assembly: InternalsVisibleTo("ZumbiBlocks.ModMenu")]
#endif
