using System.Collections;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using DrawPre;

internal sealed class EmptyObjects : IObjectTable
{
    public nint Address => 0;
    public int Length => 0;
    public IPlayerCharacter? LocalPlayer => null;
    public IEnumerable<IBattleChara> PlayerObjects => [];
    public IEnumerable<IGameObject> CharacterManagerObjects => [];
    public IEnumerable<IGameObject> ClientObjects => [];
    public IEnumerable<IGameObject> EventObjects => [];
    public IEnumerable<IGameObject> StandObjects => [];
    public IEnumerable<IGameObject> ReactionEventObjects => [];
    public IGameObject? this[int index] => null;
    public IGameObject? SearchById(ulong id) => null;
    public IGameObject? SearchByEntityId(uint id) => null;
    public nint GetObjectAddress(int index) => 0;
    public IGameObject? CreateObjectReference(nint address) => null;
    public IEnumerator<IGameObject> GetEnumerator() => Enumerable.Empty<IGameObject>().GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

internal sealed class TestCatalog : IActionCatalog
{
    public string DutyName(uint contentFinderId,uint territoryId)=>"测试副本";
    public ActionInfo Get(byte type, uint id, float? hitbox = null) => new()
    {
        Id = id, ActionType = type, NameZh = type == 1 ? "测试技能" : "非技能", Found = type == 1,
        IsPlayerAction = type == 1 && id == 119,
        IsAutoAttack = type == 1 && id is 7 or 8 or 870 or 25531,
        Shape = type == 1 ? Geometry.Interpret(2, 6, 0, hitbox) : Geometry.Unknown,
    };
    public string StatusName(uint id) => "测试状态";
    public string NpcName(uint id) => "测试实体";
}
