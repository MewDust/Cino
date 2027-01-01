namespace DrawPre;

internal interface IActionCatalog
{
    ActionInfo Get(byte type, uint id, float? hitbox = null);
    string StatusName(uint id);
    string NpcName(uint id);
    string DutyName(uint contentFinderId,uint territoryId);
}
