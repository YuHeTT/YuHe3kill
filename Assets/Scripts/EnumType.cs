public enum Group
{
    None,
    Wei,
    Shu,
    Wu,
    Qun,
    Shen
}

// 玩家回合的阶段，顺序即回合流程
public enum Period
{
    ZhunBei,    // 准备阶段：回合开始时的技能/效果
    Panding,    // 判定阶段：结算延时锦囊（乐不思蜀、闪电等）
    Mopai,      // 摸牌阶段：摸牌
    ChuPai,     // 出牌阶段：使用牌
    QiPai,      // 弃牌阶段：手牌弃至体力值
    End,        // 结束阶段：回合结束时的技能/效果
    HuiHeWai    // 回合外：不属于自己回合，响应其他角色
}

public enum HuaSe//花色
{
	HeiTao,
	HongTao,
	MeiHua,
	FangKuai,
	None
}

public enum DamageType
{
	Normal,
	Lei,
	Huo
}

public enum PlayerAndEnemy
{
    Null,
    Player,
    Enemy
}

public enum Card
{
	Jiu,
	Sha,
	Shan,
	Tao,
	GuoHeChaiQiao,
	JieDaoShaRen,
	JueDou,
	NanManRuQin,
	ShunShouQianYan,
	WanJianQiFa,
	WuXieKeJi,
	WuZhongShengYou
}

public enum Equip
{
	BaGuaZhen,
	BaiYinShiZi,
	CiXiongShuangJian,
	GuanShiFu,
	JiaMa,
	JianMa,
	QiLinGong,
	QingGangJian,
	QingLongYanYueDao,
	ZhangBaSheMao,
	ZhuGeLianNu,
	ZhuQueYuShan
}

public enum EquipType
{
	Weapon,
	Armor,
	JiaMa,
	JianMa
}
