namespace Game.Presentation.CombatViews
{
    /// <summary>
    /// Hợp đồng cung cấp metadata và đường dẫn khung hình cho ActorView & AtlasAnimationBuilder (DIP / OCP).
    /// Cho phép hoán đổi giữa bộ Voxel gốc, bộ 2x2 nâng cấp và bộ HD tương lai với 0 sửa đổi trong Game.Core.
    /// </summary>
    public interface ISpriteFrameProvider
    {
        int RegisteredClipCount { get; }
        bool HasEntity(string entityKey);
        bool TryGetClip(string entityKey, string facing, string animation, out SpriteClipInfo clipInfo);
    }
}
