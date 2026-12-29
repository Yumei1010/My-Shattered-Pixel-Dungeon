# P2-01 战士与下水道行为规格

依据 Shattered Pixel Dungeon 4.0.3 的 `0fbf411d7e785c4cd99e2459d5361e2c534d65f6`。按 [P2-01](../work-packages/phases/p2.md#p2-01) 分为 A 正向和 B 边界。以下是源码推导样本。用 `python tools/reference/warrior/check.py` 从同级 shattered-pixel-dungeon 的固定 Git 对象核对[样本与来源](../../tests/fixtures/shattered/4.0.3/warrior/cases.json)。有意改版才加 `--generate`。校验器比对符号、天赋档位、轮换和样本漂移，数值与时序仍需独立复核。

## 复现约定

N 表示正常规则可形成的局部状态，含低概率分支，不保证同一局全部达成。D 需要开发注入、故障或超出一区。每行独立重置，无挑战、无饰品或额外增益，基础战士，无子职业，满状态敌人，未注明时相邻、互见、未受控。按输入设置调用前状态，斜杠逐档配对，代价单位为 TICK。附加效果在所列钩子同步执行，额外时间和物品消耗均为零，沿用宿主动作用时。生成与恢复不推进 Actor。B 行沿用同主题 A 的未变条件。

随机列只列该分支新增的游戏随机调用，0 表示无新增。F 为 Random.Float()，I(n) 为 Random.Int(n)，N(a,b) 为 a+截断((F+F)×(b−a+1)/2)，上下界相同仍取两次。H 为英雄伤害，先 F 检查四叶草变体，无饰品再 N。C 为 Random.chances，E 为 element，R 为房间取点，默认内缩1，先横后纵各一次 IntRange。列表 shuffle 使用当前生成器，按长度递减取 I(n) 至 I(2)。以给定返回值驱动，未给定的 F 取 0.5、I 取 0、候选取首个合法格。委托 Generator、升级、寻路选点和掉落的内部消费由对应子流程记录，不能把一次委托折算成一次抽数。音效、粒子、提示与 SecureRandom 物品身份另记，不据此断言整局随机游标一致。

## H 开局和成长 · T 天赋

| 编号 | 模式 | 输入与触发 | 时序、代价与预期 | 随机 | 类与符号 |
| --- | --- | --- | --- | --- | --- |
| A-H1 | N | 新建战士，水袋快捷开 | L1，经验0，20/20，力10，攻10防5。先初始化天赋，已鉴定布甲、食物、绒布袋并记限掉、水袋，已知鉴定卷轴。装备已鉴定旧短剑，已鉴定投石3枚入槽0，每枚基础5次、不粘。布甲附零级破损纹章并记已见，已知治疗药剂、狂怒卷轴。水袋进首空槽1 | 装备分配0，投掷组独立身份 | Hero.STARTING_STR HeroClass.initHero HeroClass.initWarrior MissileWeapon.defaultQuantity ThrowingStone.baseUses |
| B-H1 | N | 关闭水袋快捷，分别在无挑战和仅 NO_ARMOR 下重开战士 | 水袋仍入包，槽1不自动放入，旧局点数与纹章不沿用。NO_ARMOR 不阻止初始布甲，两局均装备已鉴定布甲并附一枚零级破损纹章 | 0 | HeroClass.initHero Challenges.isItemBlocked HeroClass.initWarrior HeroClass.quickslotWaterskin |
| A-H2 | N | L1 经验9，获1 | 每次扣5+5L再升一级，HT=20+5(L−1)，当前HP随上限增量增加，攻防各+1。得 L2、0经验、25/25、11/6。多级循环 | 0 | Hero.earnExp Hero.maxExp Hero.updateHT |
| B-H2 | D | L30 再满155经验 | 等级封顶，经验清零，延长 Bless，不加攻防 | 0 | Hero.MAX_LEVEL Hero.earnExp |
| A-T0 | N | L1/2/3/6/7/8，无奖励点 | 一阶总点0/1/2/5/5/5，二阶0/0/0/0/1/2。扣本阶已花，按钮确认才升一级。逐项分别建局，一阶用 L2/3，二阶用 L7/8 | 0 | Hero.talentPointsAvailable Talent.tierLevelThresholds TalentButton.upgradeTalent |
| B-T0 | D | L12/13/15/21 无子职业无护甲技能，另试每项满级再点或余点0 | 一二阶上限5、6，三四阶均0。三阶测试单独注入1/2/3点，实际选子职业后 L13/14/15 才各有1/2/3总点。满级或无点关闭提升入口，状态不变。产品命令也需拒绝重复确认，原版按钮检查不能证明底层防重 | 0 | Hero.talentPointsAvailable TalentButton.maxPoints |
| A-T-HEARTY_MEAL | N | 1/2 HP6、HT25/30，吃普通食物 | 扣一份并支付3后，HP/HT严格小于0.334才回4/6，得10/12，封顶HT | 0 | Talent.onFoodEaten Food.eatingTime |
| A-T-VETERANS_INTUITION | N | 1/2 未鉴定近战、护甲，分别穿戴 | 近战鉴定倍率1.75/2.5，甲2/3。二级升级当下与穿上时直接鉴定甲，受禁用被动鉴定限制 | 0 | Talent.itemIDSpeedFactor Talent.onItemEquipped Talent.onTalentUpgraded |
| A-T-PROVOKED_ANGER | N | 1/2 护盾2吸收2，再以伤害4进入攻击触发 | 按护盾优先级降序（纹章为2）吸收，任一正盾耗尽挂5时长标记，下次进入攻击钩子加3/5得7/9并移除 | 0 | ShieldBuff.processDamage Talent.onAttackProc |
| A-T-IRON_WILL | N | 1/2 布甲带纹章 | 下次激活上限6/7，不立即补盾。无有效装备上限0 | 0 | BrokenSeal.maxShield |
| A-T-IRON_STOMACH | N | 1/2 普通食物，进食期间伤害10 | 支付3−2=1，按正剩余冷却挂保护。伤害÷4后四舍五入得3 / 置0。可同时触发饱餐 | 0 | Food.eatingTime Talent.onFoodEaten Hero.WarriorFoodImmunity |
| A-T-LIQUID_WILLPOWER | N | 1/2 HT50/55，药剂使用回调 factor=1 | 喝或投触发时 Barrier 设为 max(原值,round(factor×HT×(0.030f+0.035f×p))) 得3/6。每拍累积 min(1,盾/20)×坚守衰减系数，满1耗1 | 0 | Potion.onPotionUsed Talent.onPotionUsed Barrier.setShield ShieldBuff.setShield |
| A-T-RUNIC_TRANSFERENCE | N | 1/2 分别拆带普通、非常见、稀有、诅咒刻印的甲 | 一级仅前两类随章，二级任意非空随章。随章则甲清空，否则章清空。孤立章已有刻印时附着冲突仍可选 | 0 | BrokenSeal.canTransferGlyph Armor.detachSeal |
| A-T-LETHAL_MOMENTUM | N | 1/2 英雄、Weapon 或其 Enchantment 击杀，F=0.8 | 掉落后 F 小于0.67/1才挂时长0标记，一级照付，二级本次攻击延迟取0并摘标记，投掷完成同样消费一次 | F，满级也取 | Mob.die Hero.attackDelay Item.LethalMomentumTracker |
| A-T-IMPROVISED_PROJECTILES | N | 1/2 投普通物品落在异阵营目标 | onThrow 后致盲2/3，自己冷却50，照付投掷延迟 | 0 | Item.IMPROVISED_PROJECTILES |
| A-T-HOLD_FAST | D | 1/2/3 有 WarriorShield，在格10休息 | 付1记位置。原地每次额外DR取1–2/2–4/3–6，上限6。脱战计数与屏障衰减乘0.5/0.25/0，移位检查即摘除 | 每次防御 N(p,2p) | Hero.rest HoldFast.armorBonus HoldFast.buffDecayFactor |
| A-T-STRONGMAN | D | 1/2/3 基础力14 | 加 floor(基础力×(0.03+0.05p))，总力15/15/16，不以加成后力量递归 | 0 | Hero.STRONGMAN |
| B-T1 | N | HP9/25进食，保护已过期，盾2仅吸1，后续攻击未命中 | 不回血、不减伤、不产生破盾标记。已有标记未进入攻击钩子则不消费，到期失效 | 0 | Talent.onFoodEaten ShieldBuff.processDamage Talent.onAttackProc |
| B-T2 | N | 已有屏障8再给5，投石或冷却中投普通物，毒杀 | 屏障仍8。投石属于 MissileWeapon，二者均不触发临时投掷。毒杀不掷致命动量 | 0 | Barrier.setShield Item.IMPROVISED_PROJECTILES Mob.die |
| B-T3 | D | 无 WarriorShield 休息，或有标记后移至11 | 不新增坚守或移除旧标记，额外DR为0，衰减恢复1 | 0 | Hero.rest HoldFast.armorBonus |

## S 纹章所有权与冷却

| 编号 | 模式 | 输入与触发 | 时序、代价与预期 | 随机 | 类与符号 |
| --- | --- | --- | --- | --- | --- |
| A-S1 | N | +0布甲带章连续升级两次，拆下，附到已知无诅咒+0二阶甲再穿 | 第一次章升1，第二次不再升。拆后旧甲+1，新甲附后+1。拆附无额外 spend，空槽穿甲付1，换甲另付卸旧甲1。只有已装备甲关联盾，上限3+2×阶+钢铁意志，与甲等级无关 | 甲升级委托 Armor.upgrade，拆附0 | Armor.upgrade Armor.detachSeal Armor.affixSeal EquipableItem.timeToEquip EquipableItem.doUnequip |
| A-S2 | N | HP13/25，无盾，冷却0，布甲，非饥饿伤害1 | 正伤害且当前HP或HP+总盾−伤害≤整数HT/2，吸收前增加5盾，初值5，脱战0，冷却加150下限0。吸收后HP13盾4 | 0 | Char.damage BrokenSeal.activate |
| A-S3 | N | 续S2，无可见敌无Combo，允许回复5拍 | 每拍先减正冷却，再加脱战计数。达到5时按剩余比例返还，截断(145−75×4/5)=85，下限0并清盾。重见敌时有盾则计数归零 | 0 | BrokenSeal.act Regeneration.regenOn |
| A-S4 | N | 脱战计数4、盾4、初值5、冷却146存读，重新激活已穿甲 | 恢复 shielding、initialShield、turnsSinceEnemies、cooldown 与甲→章→刻印关系。下一拍同S3。卸甲解除关联，盾、冷却、上限全空才在 act 摘除 | 0 | BrokenSeal.restoreFromBundle ShieldBuff.restoreFromBundle Armor.activate Armor.doUnequip |
| B-S1 | N | 未知诅咒状态，或已诅咒且章无诅咒刻印，或刻印冲突取消 | 前两者拒绝，取消不拆源章。换甲已支付的时间不退。冲突选0保留目标刻印，选1用章刻印，来源为旧甲时先拆 | 0 | BrokenSeal.affixToArmor Armor.doEquip |
| B-S2 | N | 满包拆章，再试无章甲 | 首次收纳失败落英雄脚下，甲失章。再次无拆卸动作，不复制 | 0 | Armor.AC_DETACH |
| B-S3 | N | 饥饿、零伤、HP14/25受1、冷却1分别测试，另测禁止回复一拍 | 均不激活。禁止回复时正冷却不递减，脱战清盾判断仍执行 | 0 | Char.damage BrokenSeal.act |

## C 战斗 · M 生物

沿用 [COMBAT-01 至 03、BUFF-01](../acceptance/matrix.md)。本表以无额外状态的单次结算为基准。M 行五元组依次为 HP、命中、闪避、经验、给经验最高英雄等级。攻击用 C 流程，伤害及额外 DR 在各自角色攻守时取。未写额外 DR 时仍有 Char 的树肤 N(0,0)。普通移动付1/速度，攻击付1，普通死亡在英雄等级≤上限+2且未被窃取掉落时取 F 与 lootChance 比，命中才创建物品。即使概率为0也进入比较。变体沿用父类未覆写项。

| 编号 | 模式 | 输入与触发 | 时序、代价与预期 | 随机 | 类与符号 |
| --- | --- | --- | --- | --- | --- |
| A-C1 | N | COMBAT-01 攻10防5，抽0.25、0.5 | 两侧各2.5，相等命中。各侧祝福×1.25、诅咒 Hex×0.8、眩晕 Daze×0.5，攻击额外乘准确倍率，魔法快捷入口×2 | 先攻F后防F | Char.hit Random.Float |
| B-C1 | D | 双无限，再试仅隐身且能偷袭 | 无限闪避优先拒绝，后者无限命中。普通被偷袭怪防0仍走有限比较 | 无限短路0，有限F F | Char.hit Mob.defenseSkill |
| A-C2 | N | COMBAT-02 开局短剑打警觉Rat，双方无增益，全F=0.5 | 5≥1命中。先目标树肤0、鼠DR1，再短剑伤6，防御钩子后扣甲得5，鼠剩3。英雄攻击钩子先天赋再武器，最后伤害、盾、HP和死亡 | F F → N(0,0) N(0,1) → H(1,10)，另有装备钩子 | Char.attack Hero.attackProc KindOfWeapon.damageRoll MeleeWeapon.max Rat.drRoll Random.NormalIntRange |
| A-C3 | N | 沿用标准面板的近战阶t等级l，无增幅，力量缺口k取正部，英雄防御同理 | 伤害H(t+l,(5+l)(t+1))，超力s再加H(0,s)。命中取至少1的 round(基础攻×ACC/1.5^k)，延迟DLY×1.2^k。普通无增幅甲防范围为l到t×(2+l)，初始布甲0–2。甲闪避除1.5^缺口，麻痹先减半，通常四舍五入至少1。甲和武器各自掷防后减2倍各自缺力，负值不累入，最后坚守 | 防御依次树肤N、甲N(DRMin,DRMax)、武器N(0,防御值)、坚守N | Weapon.accuracyFactor Weapon.baseDelay MeleeWeapon.damageRoll Armor.evasionFactor Hero.drRoll Hero.heroDamageIntRange |
| A-C4 | N | 投石，近邻/隔一格，力10 | 命中倍率0.5/1.5，攻5/15。需力9，伤害H(2,5)+H(0,1)，全0.5得5。投掷完成照付 delay | throwPos先I(3)，命中后两次H，proc另I(3) | MissileWeapon.throwPos MissileWeapon.proc MissileWeapon.adjacentAccFactor MissileWeapon.damageRoll MissileWeapon.STRReq Item.cast |
| B-C2 | D | 防御钩子分别返回−1、0、7，DR3，易伤，另令目标钩子中死亡 | 负值跳过普通命中钩子。其余先扣甲下限0，再延迟伤害、易伤×1.33截断得0/5，再攻击钩子。目标已死不二次 damage | DR与基础伤害已取 | Char.attack Char.defenseProc |
| A-C5 | N | COMBAT-03 普通怪攻击，按攻击者、目标顺序取双方 sprite.visible 为00/01/10/11。另试英雄普通近战 | 00 同步结算并返回 true。01/10/11 播放攻击动画，返回 false，等完成回调结算。英雄在完成回调结算后清动作和目标。每次结算依次攻击、解除隐身、支付一次攻击延迟 | 各一次C1，命中才继续 | Mob.doAttack Mob.onAttackComplete Hero.onAttackComplete |
| B-C5 | D | 普通怪无精灵，另试回调前清空英雄目标或重复派发完成回调 | 怪物无精灵时同步结算一次并返回 true。英雄空目标只清动作，不再攻击或付时。怪物完成回调本身不防重，P2-02 应由调度保证只派发一次 | 无精灵沿用A-C5，空目标0 | Mob.doAttack Hero.onAttackComplete Mob.onAttackComplete |
| A-M0 | N | 单敌距2、隐匿0，睡眠/漫游，F=0.4 | 睡眠发现率1/(距离+隐匿)，醒来付1，可见转追猎否则漫游。漫游按1/(距离/2+隐匿)，刚警觉短路，锁定转追猎不额外付时。追猎优先可攻击目标，否则更新最后位置再走 | 发现F，刚警觉漫游0，漫游目的地委托 randomDestination | Mob.Sleeping Mob.Wandering Mob.Hunting |
| B-M0 | N | 麻痹，或追猎丢失且路径阻断，无替代敌 | 麻痹付1跳过。追猎可改追可见近期攻击者，重选递归有保护，失败付1，不可见转漫游。逃跑失视距6且I(6)=5触发逃脱，Passive 默认付1 | 重选与目的地委托，逃跑失视才I(距离) | Mob.act Mob.handleUnreachableTarget Mob.Fleeing Mob.Passive |
| A-M1 | N | Rat 8/8/2/1/5，Albino 12/8/2/2/5 | 普鼠普通攻防。白鼠正伤且I=0加流血，肉概率1。零伤跳过流血抽取 | 伤N(1,4)，防N(0,1)，白鼠I(2)成功再NormalFloat(2,3) | Rat.damageRoll Albino.attackProc |
| A-M2 | N | Snake 4/10/25/2/7，分别正面与偷袭 | 正面高闪避，符合偷袭时防0，种子率0.25 | 伤N(1,4) | Snake.damageRoll Mob.surprisedBy |
| A-M3 | N | Gnoll 12/10/4/2/8 | 普通追猎，金币率0.5 | 伤N(1,6)，防N(0,2) | Gnoll.damageRoll |
| A-M4 | N | GnollExile 24/15/6/2/8，距离2 | 初始被动巡游，负面转漫游，见敌并刚警觉才主动追猎。两步内避开实体可达则能打。等级合格掉2件，I=0再一件 | 伤N(1,10)，防父N(0,2)再N(0,1)，生成两件→I(2)→可选生成→逐件I(9)重试 | GnollExile.canAttack GnollExile.Passive GnollExile.rollToDropLoot |
| A-M5 | N | Swarm 50/10/5/3/9，防御钩子入伤10，右格空 | HP≥伤+2，按右左下上筛非实心、无人、可走或避让格，大型需开阔。飞行，克隆追猎，延迟1入场，占格，代数+1经验0，分得20，母体先减20再承伤。治疗药率(5−已掉数)/[30×(代数+1)] | 伤N(1,4)，分裂E，继承燃烧等另计 | Swarm.defenseProc Swarm.split Swarm.lootChance |
| B-M5 | N | 分裂四邻堵死或HP11入伤10 | 不取格、不扣克隆HP，继续原防御钩子 | 0 | Swarm.defenseProc |
| A-M6 | N | Crab 15/12/5/4/9，HermitCrab 25/12/5/4/9 | 移动0.5/1，攻击均1，肉率0.167/0.5。寄居蟹额外固定防2，等级合格另掉随机甲 | 伤N(1,7)，防N(0,4)，寄居蟹另randomArmor | Crab.baseSpeed HermitCrab.drRoll HermitCrab.rollToDropLoot |
| A-M7 | N | Slime 20/12/5/4/9，CausticSlime 20/12/5/4/9，入伤10 | 入伤x≥5取截断(4+(√(8(x−4)+1)−1)/2)，10→7，小于5不变。二阶零级近战率0.2×0.25^已掉数。酸液变体命中I=0附Ooze，等级合格另掉一团 | 伤N(2,5)，变体I(2)，掉落I(8)重抽实心且不可走格 | Slime.damage Slime.createLoot CausticSlime.attackProc CausticSlime.rollToDropLoot |
| A-M8 | N | Thief 20/12/12/5/11 或 Bandit 20/12/12/5/11，空手偷普通未装备物 | 攻击延迟0.5。命中偷一件，持物速度5/6转逃跑，被打掉金币，死亡先还物。杂物率0.03/1再乘(1/3)^已掉数。强盗成功另半时致盲、毒6–7、半时残废 | 构造oneOf戒指/神器，伤N(1,10)，防N(0,3)，randomUnequipped，强盗成功IntRange(6,7) | Thief.steal Thief.attackDelay Bandit.steal |
| B-M8 | N | 选中唯一或+1物品。另试逃跑触发 escaped，分测空手、在英雄视野内、视野外距英雄5/6。再试持物死亡 | 偷取失败不追抽，强盗不施效果。仅持物且在英雄视野外、距英雄≥6才取点。前32次拒绝 -1、英雄可见格和距原位小于⌊(32−次数)/3⌋的格，首个合格点即移位。第33次非 -1 直接移位，不再复筛。连续33次 -1 留在原位。取点后均清物，前置不符则不取点、不清物。两支均转漫游并付1。持物死亡先掉回赃物再走常规掉落 | 选物一次。无敌人直接触发，否则按B-M0失视判定。逐次委托 randomRespawnCell，普通层已排除可见及占用格 | Thief.steal Bandit.steal Mob.Fleeing Thief.escaped RegularLevel.randomRespawnCell Thief.rollToDropLoot |

## P 放置与轮换 · Q 幽灵

三种任务怪初态均为漫游，每次漫游选点调用父类两次，按英雄在 passable 图上的距离取较近者，同距取首个。

供 [P1-06](../work-packages/phases/p1.md#p1-06) 记录请求顺序。A-P1 至 P4 首句是替换与洗牌前的有序输入。每次牌空才补，先加稀有，再对每张取 F，即使没有替代类也消费。阈值为 0.02×RatSkull 倍率，严格小于时 Rat→Albino、Gnoll→GnollExile、Crab→HermitCrab、Slime→CausticSlime、Thief→Bandit。洗牌后从头取。下述坐标用行优先、宽32的受控网格，入口(2,2)，出口(24,24)，其余候选另行指定，远端格可走开阔、无障碍或实体。位置样本独立于完整地图建造。

| 编号 | 模式 | 输入与触发 | 时序、代价与预期 | 随机 | 类与符号 |
| --- | --- | --- | --- | --- | --- |
| A-P1 | N | 深1，非返程 | Rat Rat Rat Snake。初生8，补两轮，日常上限0，禁止同室追加 | 每轮4F→shuffle | MobSpawner.getMobRotation RegularLevel.createMobs |
| A-P2 | N | 深2，普通层配额I(3)=0 | Rat Rat Snake Gnoll Gnoll。初生5 | 配额I(3)，每轮5F→shuffle | MobSpawner.standardMobRotation RegularLevel.mobLimit |
| A-P3 | N | 深3，大层I=1 | Rat Snake Gnoll Gnoll Gnoll Swarm Crab。ceil((3+3+1)×1.33)=10 | 配额I(3)，每轮7F→shuffle | MobSpawner.standardMobRotation RegularLevel.mobLimit |
| A-P4 | N | 深4，I=2，稀有F=0.01，末张替代F=0 | Gnoll Swarm Crab Crab Slime Slime。初生9，追加Thief再替换成Bandit。稀有F=0.025则不追加 | 配额I(3)，每轮稀有F→6或7F→shuffle，实例化贼另oneOf | MobSpawner.addRareMobs MobSpawner.swapMobAlts Level.createMob |
| A-P5 | N | 深2，幽灵抽1未生成，普通层配额抽0。首房边界(18,18)到(23,22)，依次取有陷阱的(19,20)、(20,20)、(21,20)，追加I=0 | 幽灵先行。配额3+深度%5+I(3)，大层乘1.33上取整。按标准房权重展开洗牌，先创建整批并逐只判冠军。拒陷阱格659，首只660，追加661。下只切换房间。全体脚下高草、犁草改草并去遮挡 | Q1→配额→房shuffle→逐只按需补牌、实例化、冠军计数减1并取I(6)（无挑战也取）→R重试→有剩余且深>1才I(4)→可选R | SewerLevel.createMobs RegularLevel.createMobs Level.rollForChampion ChampionEnemy.rollForChampion Room.random |
| B-P1 | D | 同室前30点轮流命中怪物、入口视域或步距≤8、不可走、实心、房禁放、出口、陷阱、植物、大型窄格，第31点合法 | 第31次仍取点但计数为负不落位，换下一房重试队首。追加失败也保留队首。堆本身不在拒绝表内。全图无合法点时外循环无上界，测试需限步并报首个失败，不能声称原版返回失败 | R×31，不重抽怪 | RegularLevel.createMobs |
| A-P6 | N | 补怪低于上限，英雄存活，路径11、12 | 取怪后非被动改漫游，按可走或避让图拒11收12，成功等 respawnCooldown。满额直接等冷却 | 重算配额，取怪及冠军，再逐次randomRespawnCell | MobSpawner.act Level.spawnMob |
| B-P2 | D | 补怪无格或决斗中 | 外层最多30次，取格各至多30次，失败不入场，已抽牌不退。决斗短路不调用 spawnMob。两者1拍再试 | 前者取怪与选房选格，后者仅配额 | Level.spawnMob RegularLevel.randomRespawnCell MobSpawner.act |
| A-P7 | N | 深5，房型I=0/1/2/3 | 菱形、围墙、细柱、粗柱房绘制时各在中心放唯一Goo。鼠王房中心另放RatKing。普通 createMobs 空，无补怪器，不能套深4牌组 | I(4)，房绘制及中心委托，鼠王房金币逐堆IntRange(5,20) | GooBossRoom.DiamondGooRoom DiamondGooRoom.Goo WalledGooRoom.Goo ThinPillarsGooRoom.Goo ThickPillarsGooRoom.Goo RatKingRoom.RatKing SewerBossLevel.addRespawner |
| A-P8 | N | 首次与睡眠鼠王对话，无皇冠再对话 | 首次唤醒转漫游，之后普通对话，不选敌，速度2，无限闪避。皇冠交互延后 | 0 | RatKing.interact RatKing.chooseEnemy |
| A-Q1 | N | 未生成，深2/3/4分别首次抽0，出口房先出口后(23,24) | 条件概率1/3、1/2、1。拒−1、实心、不够开阔及出口，落791。置spawned，记深度、类型深度−1，given和processed为假。幽灵飞行、大型、漫游目的地排除堆和出口 | I(5−深度)含I(1)→R重试→Q2 | Ghost.spawn Ghost.randomDestination |
| A-Q2 | N | 生成当场，阶抽甲2武3，等级F=0.8，刻印F=0.2 | 甲武独立按10/6/3/1选2–5阶，生成武器后清等级、附魔与诅咒，共用等级分界0.5/0.8/0.95得+2。先生成附魔及刻印，再按≤0.2×纸片倍率共同保留。回访不重抽 | C甲→C武→Generator.random→F→武甲依次upgrade→随机附魔→随机刻印→F | Ghost.spawn Ghost.storeInBundle |
| B-Q1 | N | 深1或已生成，再试深2抽1 | 前两种不抽，后者本层跳过，下层再试。出口房无可用格的构造输入会无限取点，应在工具侧限步 | 0或I(3) | Ghost.spawn |
| A-Q3 | N | 英雄首谈，候选入口房、视野内、被占、窄格、(20,20) | 按类型建任务怪，用幽灵自身作为大型取格参数。非入口标准房内缩1，视野外无人、可走非实心、开阔、房允许、非出口，成功在660入场后才置given，无额外时间。再谈只提示 | 每轮randomRoom原地洗全部房间取首个标准房，非入口房才R(1) | Ghost.interact RegularLevel.randomRespawnCell RegularLevel.randomRoom |
| B-Q2 | D | 30次取格失败，重谈成功，异层process或重复process | −1不入场且不置given，可再试。仅已生成、已接、同层且未处理能计分一次 | 失败至多30轮，process为0 | Ghost.interact Ghost.process |
| A-Q4 | N | 深2 FetidRat 20/12/5/4/5，非水中英雄 | 防御钩子在自身格播20恶臭气。攻击I=0附Ooze，英雄不在水扣任务分50。死亡走Q7 | 伤N(1,4)，防鼠N(0,1)再N(0,2)，攻击I(3) | FetidRat.defenseProc FetidRat.attackProc FetidRat.die |
| A-Q5 | N | 深3 GnollTrickster 20/16/5/5/8，隔格无遮挡，连续命中I=2/2/3 | 禁相邻，远程需可攻或弹道到达。先增连击再加I得3/4/6，>2中毒值减1，≥6且未燃则点燃，可燃格播4火。第二击起每次扣50。追猎移动重置连击并尝试后撤。死亡投射物归零级、去诅咒、数量折半上取整 | 伤N(1,6)，防N(0,2)，命中I(4)，掉落委托 | GnollTrickster.canAttack GnollTrickster.attackProc GnollTrickster.getCloser GnollTrickster.createLoot |
| A-Q6 | N | 深4 GreatCrab 25/12/0/6/9，正面/麻痹后，连续追三次 | 见当前非隐形目标、非睡眠且未麻痹时无限闪避；目标是英雄时另挡法杖和牧师法术直伤，挡英雄扣50。麻痹或偷袭可破，环境伤不挡。追两步停一次仍付移动时间，死亡肉2 | 伤N(1,7)，防N(0,4)，格挡音调另F | GreatCrab.defenseSkill GreatCrab.damage GreatCrab.getCloser |
| A-Q7 | N | 三种任务怪分别同层死亡，存读，回谈选甲 | 死亡后process置processed、加1000分。按sadGhost恢复标志、层、类型、候选与可选附魔刻印。确认才应用所选效果、鉴定、拾取付pickupDelay，幽灵消失，清两候选与地标。processed且两候选空为完成 | 死亡沿M，确认不重抽 | Ghost.process Ghost.restoreFromBundle WndSadGhost.selectReward Ghost.complete Item.doPickUp |
| B-Q3 | N | 预览取消，再满包确认武器 | 取消保留两候选。拾取失败落幽灵格，不付拾取时间，任务仍完成，回访无第二份 | 0 | WndSadGhost.selectReward Ghost.completed |

## G 粘咕状态迁移

| 编号 | 模式 | 输入与触发 | 时序、代价与预期 | 随机 | 类与符号 |
| --- | --- | --- | --- | --- | --- |
| A-G1 | N | 深5睡眠100/100，首次警觉或受伤 | 首次绑定血条封层，入口变水并初始化挑战资格。非睡眠行动也调用封层，已锁时不重复初始化。经验10，常态攻10防8 | 封层0，发现沿M0 | Goo.notice Goo.damage Goo.act SewerBossLevel.seal |
| A-G2 | N | 51血受1普通伤害后在水上行动 | 首次≤半血触发狂暴，攻15防×1.5。非免疫受伤给锁层计时加1.5×传入伤害。行动前非飞行且缺血回1，扣锁时1.5、失挑战资格，回51解除狂暴，随后再决策 | 0 | Goo.damage Goo.act Goo.defenseSkill |
| A-G3 | N | 未蓄力，干地51/50血，分支抽1 | 普攻付1，伤1–8/1–12，防另0–2。命中钩子I=0附Ooze。可见等回调，不可见直接结算 | I(5)/I(2)→C1→目标DR→N伤→I(3)，自身防N(0,2) | Goo.doAttack Goo.damageRoll Goo.attackProc |
| A-G4 | N | 追猎相邻抽0，下一拍目标退至距2、双向弹道通 | 0→1警告付1，1→2再付1，2出手付1。命中值20/30，伤N(3,24)/N(3,36)，掷伤时清蓄力。对英雄失资格扣100一次 | 首拍I(5)/I(2)，次拍0，末拍不抽分支，按G3命中流程 | Goo.canAttack Goo.doAttack Goo.attackSkill Goo.damageRoll |
| B-G1 | N | 蓄力1或2时离开追猎、尝试靠近或远离，另测单向遮挡及距3 | 非追猎行动开始清零，移动尝试即清零。超距或任一方向阻塞不能蓄力打击，不凭失去射线直接扣分 | 取消0，后续行动沿M | Goo.act Goo.getCloser Goo.getFurther Goo.canAttack |
| B-G2 | N | 干地满血蓄力2打防5英雄，攻防F分别为0.0625和0.75，或蓄力1时存读 | 1.25<3.75，落空仍由attack收尾归零、扣100、失资格，无伤害抽取。恢复pumpedUp、healInc、AI和HP，非睡眠重绑血条，半血显示流血，1继续到2不重抽 | 落空仅命中比较，恢复0 | Goo.attack Goo.restoreFromBundle |
| A-G5 | N | 击杀，团数抽3，首邻不可走 | 先普通死亡，解锁恢复入口，原位掉本层WornKey，团数2/3/4权重6/3/1，各自重抽至可走邻格，可重复同格。结算徽章，Boss分+1000 | M死亡→C→逐团I(8)重试 | Goo.die SewerBossLevel.unseal |
| B-G3 | D | 强化Boss，120上限，连续水中缺血三拍，离水后再入，蓄力抽0 | 回1/2/3，离水重置1，锁时系数1。蓄力直接0→2，支付将目标冷却向上取整后限制在1–3倍攻击延迟内的时间 | 仅蓄力分支I(5)或I(2) | Goo.STRONGER_BOSSES Goo.doAttack |

## 交付边界和依赖

- P2-03 以 BrokenSeal、Armor、WarriorShield 的关联为核心。原始短剑与投石属于通用装备，投石不触发临时投掷。刻印转移依赖甲的刻印类别和诅咒状态。药剂屏障与纹章盾分开保存。P3 负责装备、药剂、食物、任务奖励及掉落生成器的完整物品行为。
- 延后狂战士、角斗士及其专属天赋和机制。基础三阶两项保留开发样本，转职面具、皇冠、职业甲及英勇飞跃、冲击波、忍耐、鼠王能力不纳入一区。Combo 对脱战计数、其他职业转化天赋、神器及挑战修正仅保留已列接口。
- P1-06 消费 P/Q 的放置条件，围绕奖励请求保留可控响应。特殊房通用敌人、拟态宝箱、雕像、物品召唤与跨区来客不计入自然轮换，需在对应房间、物品及 P4 流程另验。P2-02 复核战斗调度和状态组合，P4 复核任务与 Boss 全链。本文未执行原版游戏或产品回放。
