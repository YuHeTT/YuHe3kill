using System;
using System.Collections.Generic;

/// <summary>一个武将的静态配置。</summary>
public sealed class HeroDef
{
    public string Id;
    public string EndName;

    /// <summary>体力上限。0 表示使用场景 General 上的 HPmax / 默认值。</summary>
    public int MaxHp;

    /// <summary>性别：true = 男，false = 女。</summary>
    public bool IsMan;

    /// <summary>势力。</summary>
    public Group Group;

    /// <summary>选将 UI 使用的预制体路径（Resources 相对路径）。</summary>
    public string PrefabPath;

    /// <summary>给 SkillHost 添加技能。P1 阶段全部为空。</summary>
    public Action<SkillHost> AddSkills;
}

/// <summary>
/// 武将 ID → 体力 + 技能列表。
///
/// 这是 thisname 唯一应该出现的地方：
/// - 新增武将：加一条 HeroDef；
/// - 新增技能：在 AddSkills 里 Add；
/// - 具体技能类放在 Assets/Scripts/Skills/Heroes/。
///
/// P1 只放体力，不接任何技能，避免改变现有对局行为。
/// </summary>
public static class HeroDatabase
{
    private static readonly Dictionary<string, HeroDef> defs =
        new Dictionary<string, HeroDef>(StringComparer.Ordinal)
        {
            // 当前测试值；标准周瑜 3，界周瑜按实际配置。
            ["ZhouYu_Jie"] = new HeroDef
            {
                Id = "ZhouYu_Jie",
                EndName = "界周瑜",
                IsMan = true,
                Group = Group.Wu,
                PrefabPath = "WuJiang/ZhouYu_Jie",
                MaxHp = 5,
                AddSkills = host =>
                {
                    host.Add(new YingZiSkill());
                    host.Add(new FanJianSkill());
                }
            },

            ["SunQuan_Jie"] = new HeroDef
            {
                Id = "SunQuan_Jie",
                EndName = "界孙权",
                IsMan = true,
                Group = Group.Wu,
                PrefabPath = "WuJiang/SunQuan_Jie",
                MaxHp = 7,
                AddSkills = host =>
                {
                    host.Add(new ZhiHengSkill());
                }
            },

            ["GanNing"] = new HeroDef
            {
                Id = "GanNing",
                EndName = "甘宁",
                IsMan = true,
                Group = Group.Wu,
                PrefabPath = "WuJiang/GanNing",
                MaxHp = 10,
                AddSkills = host =>
                {
                    host.Add(new QiXiSkill());
                }
            },

            ["LiuBei"] = new HeroDef
            {
                Id = "LiuBei",
                EndName = "刘备",
                IsMan = true,
                Group = Group.Shu,
                PrefabPath = "WuJiang/LiuBei",
                MaxHp = 12,
                AddSkills = host =>
                {
                    
                }
            },

            ["XiaHouDun_Jie"] = new HeroDef
            {
                Id = "XiaHouDun_Jie",
                EndName = "界夏侯惇",
                IsMan = true,
                Group = Group.Wei,
                PrefabPath = "WuJiang/XiaHouDun_Jie",
                MaxHp = 6,
                AddSkills = host =>
                {
                    host.Add(new GangLieSkill());
                    host.Add(new QingJianSkill());
                }
            },

            ["HuangGai"] = new HeroDef
            {
                Id = "HuangGai",
                EndName = "黄盖",
                IsMan = true,
                Group = Group.Wu,
                PrefabPath = "WuJiang/HuangGai",
                MaxHp = 9,
                AddSkills = host =>
                {
                    host.Add(new KuRouSkill());
                }
            },

            ["DY2"] = new HeroDef
            {
                Id = "DY2",
                EndName = "丁宇",
                IsMan = true,
                Group = Group.Shen,
                PrefabPath = "WuJiang/DY2",
                MaxHp = 1,
                AddSkills = host =>
                {
                    host.Add(new XiaoChouSkill());
                    host.Add(new ShengRenSkill());
                    host.Add(new GouJiaoSkill());
                }
            },

            ["ZhengYanLin"] = new HeroDef
            {
                Id = "ZhengYanLin",
                EndName = "郑艳林",
                IsMan = true,
                Group = Group.Shen,
                PrefabPath = "WuJiang/ZhengYanLin",
                MaxHp = 7,
                AddSkills = host =>
                {
                    host.Add(new GouWeiSkill());
                    host.Add(new XiongCanSkill());
                    host.Add(new KuangFeiSkill());
                }
            },

            ["XuYuCheng"] = new HeroDef
            {
                Id = "XuYuCheng",
                EndName = "徐钰程",
                IsMan = true,
                Group = Group.Shen,
                PrefabPath = "WuJiang/XuYuCheng",
                MaxHp = 3,
                AddSkills = host =>
                {
                    host.Add(new TouShuSkill());
                    host.Add(new DiXianSkill());
                }
            },

            ["GuanGe"] = new HeroDef
            {
                Id = "GuanGe",
                EndName = "管哥",
                IsMan = true,
                Group = Group.Shen,
                PrefabPath = "WuJiang/GuanGe",
                MaxHp = 4,
                AddSkills = host =>
                {
                    host.Add(new DaoGuanSkill());
                    host.Add(new DianWuSkill());
                    host.Add(new JiKeSkill());
                    host.Add(new FengKuangSkill());
                }
            },

            ["WangLuQi"] = new HeroDef
            {
                Id = "WangLuQi",
                EndName = "王璐琦",
                IsMan = true,
                Group = Group.Shen,
                // 暂无独立武将预制体，先复用现有测试预制体。
                PrefabPath = "WuJiang/GuanGe",
                MaxHp = 4,
                AddSkills = host =>
                {
                    host.Add(new NeiJuanSkill());
                    host.Add(new BaiPiaoSkill());
                    host.Add(new FengShenSkill());
                    host.Add(new LaoLiuSkill());
                }
            },

            ["TongJiaLin"] = new HeroDef
            {
                Id = "TongJiaLin",
                EndName = "仝家霖",
                IsMan = true,
                Group = Group.Shen,
                PrefabPath = "WuJiang/TongJiaLin",
                MaxHp = 4,
                AddSkills = host =>
                {
                    host.Add(new HengXinSkill());
                    host.Add(new DaShiSkill());
                    host.Add(new KuTouSkill());
                }
            },

            ["ZhuGeLiang_Jie"] = new HeroDef
            {
                Id = "ZhuGeLiang_Jie",
                EndName = "界诸葛亮",
                IsMan = true,
                Group = Group.Shu,
                PrefabPath = "WuJiang/ZhuGeLiang_Jie",
                MaxHp = 6,
                AddSkills = host =>
                {
                    host.Add(new GuanXingSkill());
                    host.Add(new KongChengSkill());
                }
            }

        };

    public static bool TryGet(string heroId, out HeroDef def)
    {
        return defs.TryGetValue(heroId ?? string.Empty, out def);
    }

    /// <summary>选将界面用：全部已配置武将。</summary>
    public static IEnumerable<HeroDef> All => defs.Values;

    public static HeroDef Get(string heroId)
    {
        return TryGet(heroId, out HeroDef def) ? def : null;
    }

    public static void Build(string heroId, SkillHost host)
    {
        if (TryGet(heroId, out HeroDef def))
            def.AddSkills?.Invoke(host);
    }

    public static int GetMaxHp(string heroId)
    {
        return TryGet(heroId, out HeroDef def) ? def.MaxHp : 0;
    }
}
