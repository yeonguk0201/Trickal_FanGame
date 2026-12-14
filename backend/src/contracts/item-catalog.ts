export type ItemRarity = 'COMMON' | 'UNCOMMON' | 'RARE' | 'EPIC';

// Player HP values (MaxHealthFlat, HealOnKillEveryN magnitude) are half-heart units: 2 = 1 heart.
export interface ItemEffectData {
  type: string;
  magnitude?: number;
  healthThreshold?: number;
  secondaryMagnitude?: number;
  integerAmount?: number;
  minimumDistance?: number;
  maximumDistance?: number;
  radius?: number;
  intervalSeconds?: number;
  spreadAngleDegrees?: number;
  scaleMultiplier?: number;
  durationSeconds?: number;
  // Stack-0: how the effect limits or grows as the same artifact is held again. No object = it repeats in full.
  stack?: ItemEffectStackData;
}

// Stack-0 (plan 33 §3.7): an artifact can be held any number of times. `limit` stops the effect at that many stacks
// (0 or absent = no limit). From the second stack each stack adds the *PerStack values; at stepStartStack and every
// stepInterval stacks after, up to stepCount times, the *PerStep values are added (integerAmountPerStep is signed, so
// an "every N hits" count can fall, never below 1).
export interface ItemEffectStackData {
  limit?: number;
  magnitudePerStack?: number;
  secondaryMagnitudePerStack?: number;
  radiusPerStack?: number;
  stepStartStack?: number;
  stepInterval?: number;
  stepCount?: number;
  integerAmountPerStep?: number;
  magnitudePerStep?: number;
  healthThresholdPerStep?: number;
}

export interface ItemCatalogEntry {
  id: string;
  name: string;
  description: string;
  rarity: ItemRarity;
  isActive: boolean;
  // Stack-0: for an artifact, the effect cap. It is acquired any number of times; past maxStacks held (0 = never)
  // another one changes nothing, so rewards stop offering it. Single-use spells and 권능 keep 1.
  maxStacks: number;
  effects: readonly ItemEffectData[];
  // Exclusive-0: effects added only when the Run's character is exclusiveCharacterId. Every character gets
  // `effects`. The seed stores `effects` only; the description names the exclusive part.
  exclusiveCharacterId?: string;
  exclusiveEffects?: readonly ItemEffectData[];
}

export const ITEM_CATALOG = [
  {
    id: 'item-01',
    name: '급조한 목검',
    description: '공격력이 스택당 5% 증가합니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'AttackDamagePercent', magnitude: 0.05 }],
  },
  {
    id: 'item-12',
    name: '녹슨 송곳',
    description: '치명타 확률이 스택당 3%p 증가합니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'CriticalChance', magnitude: 0.03 }],
  },
  {
    id: 'item-04',
    name: '낡은 화살',
    description: '공격속도가 스택당 10% 증가합니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'AttackSpeedPercent', magnitude: 0.1 }],
  },
  {
    id: 'item-14',
    name: '광기의 가면',
    description: '1초마다 반경 2.5m의 주변 적에게 공격력의 20% 피해를 줍니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      {
        type: 'AttackDamageAura',
        magnitude: 0.2,
        radius: 2.5,
        intervalSeconds: 1,
        stack: { magnitudePerStack: 0.05, radiusPerStack: 0.2 },
      },
    ],
  },
  {
    id: 'item-02',
    name: '풍선 갑옷',
    description:
      '최대 HP가 1칸 증가하고 획득 시 최대 HP의 50%만큼 방어막을 얻습니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'MaxHealthFlat', magnitude: 2 },
      { type: 'ShieldOnAcquireMaxHealthPercent', magnitude: 0.5 },
    ],
  },
  {
    id: 'item-03',
    name: '도깨비 감투',
    description:
      'HP가 30% 이하일 때 이동속도가 25% 증가합니다. 2개째부터 하나당 5%p 더 오르고, 3·5·7·9개째에 발동 HP 기준이 5%p씩 올라 50%까지 늘어납니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      {
        type: 'MoveSpeedPercentBelowHealth',
        magnitude: 0.25,
        healthThreshold: 0.3,
        stack: {
          magnitudePerStack: 0.05,
          stepStartStack: 3,
          stepInterval: 2,
          stepCount: 4,
          healthThresholdPerStep: 0.05,
        },
      },
    ],
  },
  {
    id: 'item-08',
    name: '코미의 베개',
    description:
      '적 6마리 처치마다 HP를 반 칸 회복합니다. 스택마다 필요한 처치 수가 1 줄어듭니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 6,
    effects: [
      {
        type: 'HealOnKillEveryN',
        magnitude: 1,
        integerAmount: 6,
        stack: {
          limit: 6,
          stepStartStack: 2,
          stepInterval: 1,
          stepCount: 5,
          integerAmountPerStep: -1,
        },
      },
    ],
  },
  {
    id: 'item-15',
    name: '장난감 망원경',
    description:
      '공격력이 15% 증가하고 2~6m 거리에서 추가 피해가 최대 40% 증가하며 사거리가 30% 증가합니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.15 },
      {
        type: 'DistanceDamage',
        magnitude: 0.4,
        minimumDistance: 2,
        maximumDistance: 6,
        stack: { magnitudePerStack: 0.08 },
      },
      {
        type: 'ProjectileLifetimePercent',
        magnitude: 0.3,
        stack: { limit: 1 },
      },
    ],
  },
  {
    id: 'item-11',
    name: '다야의 다이아몬드 커터',
    description:
      '공격력이 8%, 이동속도가 3% 증가합니다. 기본 공격이 적을 맞히면 그 적의 위치에서 상하좌우 4방향으로 소형 투사체가 분열합니다. 분열탄은 피해가 50%, 크기가 기본 탄의 50%이고 사거리가 짧으며 다시 분열하지 않습니다. 다른 아이템의 관통이 있으면 본탄은 계속 날아가며 맞힐 때마다 분열하고, 분열탄도 관통을 물려받아 방금 맞힌 적을 다시 맞힙니다. 디버프 걸린 적에게 주는 직접 피해가 20% 증가합니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.08 },
      { type: 'MoveSpeedPercent', magnitude: 0.03 },
      {
        type: 'SplitOnHit',
        secondaryMagnitude: 0.5,
        integerAmount: 4,
        maximumDistance: 3,
        scaleMultiplier: 0.5,
        stack: { limit: 1 },
      },
      {
        type: 'DirectDamagePercentVsDebuffed',
        magnitude: 0.2,
        stack: { magnitudePerStack: 0.05 },
      },
    ],
  },
  {
    id: 'item-13',
    name: '에르핀의 지팡이',
    description:
      '공격력이 5%, 최대 SP가 1 증가하고 고학년 스킬 쿨타임이 8% 줄어듭니다. 에르핀 전용: 저학년 스킬 투사체가 2개 추가됩니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.05 },
      { type: 'MaxSP', integerAmount: 1, stack: { limit: 1 } },
      {
        type: 'UltimateCooldownReductionPercent',
        magnitude: 0.08,
        stack: { limit: 30, magnitudePerStack: 0.03 },
      },
    ],
    exclusiveCharacterId: 'erpin',
    exclusiveEffects: [
      {
        type: 'SkillProjectileBonusAtSP',
        healthThreshold: 1,
        integerAmount: 2,
        stack: { limit: 1 },
      },
    ],
  },
  {
    id: 'spell-catch-that-one',
    name: '저놈 잡아라',
    description: '다음에 입장한 전투방에서 기본 공격 피해가 10% 증가합니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'NextCombatRoomAttackDamagePercent', magnitude: 0.1 }],
  },
  {
    id: 'spell-final-sprint',
    name: '막판 스퍼트',
    description: '보스방에서 공격속도가 30%, 이동속도가 5% 증가합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      { type: 'BossRoomAttackSpeedPercent', magnitude: 0.3 },
      { type: 'BossRoomMoveSpeedPercent', magnitude: 0.05 },
    ],
  },
  {
    id: 'spell-afterimage',
    name: '그건 내 잔상',
    description: '스택당 이동속도가 10%, 공격속도가 5% 증가합니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 3,
    effects: [
      { type: 'MoveSpeedPercent', magnitude: 0.1 },
      { type: 'AttackSpeedPercent', magnitude: 0.05 },
    ],
  },
  {
    id: 'artifact-life-gem',
    name: '생명의 보석',
    description:
      'HP가 30% 이하가 되면 3초간 최대 HP의 45%를 회복합니다. 층마다 한 번 발동합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 12,
    effects: [
      {
        type: 'HealOverTimeBelowHealthOnce',
        magnitude: 0.45,
        healthThreshold: 0.3,
        durationSeconds: 3,
        stack: { limit: 12, magnitudePerStack: 0.05 },
      },
    ],
  },
  {
    id: 'artifact-30kg-kettlebell',
    name: '30KG 케틀벨',
    description:
      '스택당 저학년·고학년 스킬 피해가 25% 증가하고 이동속도가 10% 감소합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'SkillDamagePercent', magnitude: 0.25 },
      { type: 'MoveSpeedPenaltyPercent', magnitude: 0.1 },
    ],
  },
  {
    id: 'artifact-clear-weather-card',
    name: '날씨는 맑음 카드',
    description: '기본 공격 10회 적중마다 공격력의 150% 번개 피해를 줍니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      {
        type: 'BasicAttackHitLightning',
        magnitude: 1.5,
        integerAmount: 10,
        stack: {
          magnitudePerStack: 0.2,
          stepStartStack: 2,
          stepInterval: 2,
          stepCount: 8,
          integerAmountPerStep: -1,
        },
      },
    ],
  },
  {
    id: 'single-spell-aroma-therapy',
    name: '아로마 테라피',
    description:
      '사용하면 SP를 최대치보다 1 많게 즉시 회복합니다. 초과분은 SP를 사용해 최대치 이하가 되면 사라지며, 이미 초과 충전 상태면 사용할 수 없습니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'RestoreAllSPWithOvercharge', integerAmount: 1 }],
  },
  {
    id: 'single-spell-meditation-time',
    name: '명상의 시간',
    description:
      '사용하면 12초 동안 1초마다 SP를 반 칸씩 최대치까지 회복합니다. 방과 층을 이동해도 유지되며, 다시 사용하면 지속 시간이 처음부터 갱신됩니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'RegenerateSPHalvesOverTime',
        integerAmount: 1,
        intervalSeconds: 1,
        durationSeconds: 12,
      },
    ],
  },
  {
    id: 'single-spell-catch-that-one',
    name: '저놈 잡아라',
    description:
      '전투 중인 방에서 사용하면 그 방에 있는 동안 기본 공격 피해가 10% 증가합니다. 방을 떠나면 해제되며, 시작방·보상방이나 이미 클리어한 방에서는 사용할 수 없습니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'CurrentRoomBasicAttackDamagePercent', magnitude: 0.1 }],
  },
  {
    id: 'single-spell-afterimage',
    name: '그건 내 잔상',
    description:
      '전투 중인 방에서 사용하면 현재 층 시작방으로 탈출합니다. 탈출한 방은 다시 들어가면 처음부터 전투가 시작되며, 부순 장애물과 바닥의 보상은 그대로 남습니다. 시작방이나 전투 중이 아닌 방에서는 사용할 수 없습니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'EscapeToFloorStartRoom' }],
  },
  {
    id: 'single-spell-final-sprint',
    name: '막판 스퍼트',
    description:
      '아직 클리어하지 않은 보스방에서 사용하면 그 방에 있는 동안 공격속도가 30%, 이동속도가 5% 증가합니다. 방을 떠나면 해제되며, 보스방 밖이나 클리어한 보스방에서는 사용할 수 없습니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'CurrentBossRoomSpeedPercent',
        magnitude: 0.3,
        secondaryMagnitude: 0.05,
      },
    ],
  },
  {
    id: 'single-spell-armor-festival-invitation',
    name: '갑옷축제 초대장',
    description:
      '사용하면 방어막 2칸을 얻습니다. 이미 있는 방어막에 더해집니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'GainShield', magnitude: 4 }],
  },
  {
    id: 'single-spell-amelia-love-letter',
    name: '아멜리아의 러브레터',
    description:
      '사용하면 캐릭터 주변에 HP 1칸을 회복하는 딸기맛 캡슐 2개가 떨어집니다. HP가 가득 차 있으면 딸기맛 캡슐은 바닥에 남습니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'SpawnHealthPickups', integerAmount: 2 }],
  },
  {
    id: 'single-spell-random-coin',
    name: '랜덤코인',
    description:
      '사용하면 골드를 2~10 사이에서 무작위로 얻습니다. 골드가 이미 가득 차 있으면 사용할 수 없습니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'GainRandomGold', integerAmount: 2, magnitude: 10 }],
  },
  {
    id: 'single-spell-decisive-strike',
    name: '회심의 일격',
    description:
      '전투 중인 방에서 사용하면 그 방에 있는 동안 치명타 확률이 15%p, 치명타 피해가 50%p 증가합니다. 방을 떠나면 해제되며, 시작방·보상방이나 이미 클리어한 방에서는 사용할 수 없습니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'CurrentRoomCriticalBonus',
        magnitude: 0.5,
        secondaryMagnitude: 0.15,
      },
    ],
  },
  {
    id: 'single-spell-membership-card',
    name: '멤버십카드',
    description:
      '상점에서 사용하면 그 상점에 남아 있는 상품이 모두 무료가 됩니다. 다시 방문해도 유지되며, 다른 상점에는 적용되지 않습니다. 상점 밖에서는 사용할 수 없습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'FreeCurrentShopOffers' }],
  },
  {
    id: 'artifact-sist-fake-wings',
    name: '시스트의 가짜 날개',
    description:
      '날아다니며 구덩이와 장애물 위를 지나갈 수 있습니다. 벽·닫힌 문·상자는 통과하지 못하고 피해는 그대로 받습니다. 황금상자에서만 얻을 수 있습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'Flight', stack: { limit: 1 } }],
  },
  {
    id: 'jjangsem-bigwood-fruit',
    name: '빅우드의 열매',
    description:
      '사용하면 10초 동안 받는 피해가 하트 반 칸씩 줄고, 피해를 받을 때마다 2초 뒤 그 피해에 하트 1칸을 더해 회복합니다. 방어막이 막은 피해는 회복하지 않으며, 사망하면 효과가 끝납니다. 다이아몬드 상자에서만 얻을 수 있습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'ReduceAndRecoverDamageTaken',
        magnitude: 1,
        integerAmount: 2,
        intervalSeconds: 2,
        durationSeconds: 10,
      },
    ],
  },
  {
    id: 'jjangsem-melune-card',
    name: '멜룬카드',
    description:
      '사용하면 현재 방의 열지 않은 상자와 바닥의 딸기맛 캡슐·소다맛 캡슐·골드·열쇠·폭탄을 하나씩 복제합니다. 복제한 상자는 내용물을 따로 추첨하며 같은 방법(열쇠·폭탄)으로 엽니다. 복제할 것이 없는 방에서는 사용할 수 없습니다. 다이아몬드 상자에서만 얻을 수 있습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'DuplicateRoomChestsAndPickups' }],
  },
  {
    id: 'artifact-kanna-cannon',
    name: '칸나의 대포',
    description:
      '기본 공격 투사체의 크기가 스택당 50% 커집니다. 피해·탄속·사거리는 그대로입니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'ProjectileSizePercent', magnitude: 0.5 }],
  },
  {
    id: 'artifact-bibi-snot',
    name: '비비의 수은',
    description:
      '기본 공격이 적중하면 15% 확률로 적을 중독시키며, 2개째부터 하나당 확률이 3%p 오릅니다. 중독은 4초 동안 1초마다 공격력의 15%씩 피해를 주며 3번까지 중첩되고, 다시 걸리면 지속 시간이 갱신됩니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      {
        type: 'BasicAttackPoison',
        magnitude: 0.15,
        secondaryMagnitude: 0.15,
        integerAmount: 3,
        intervalSeconds: 1,
        durationSeconds: 4,
        stack: { magnitudePerStack: 0.03 },
      },
    ],
  },
  {
    id: 'artifact-giant-potion',
    name: '거대화 물약',
    description:
      '몸이 30% 커지고(2개까지) 기본 공격 피해가 20%, 최대 HP가 3칸 증가하지만 이동속도가 20% 감소합니다(여러 개면 곱으로 감소). 스킬 피해는 그대로입니다. 피격 판정은 기본의 2배까지만 커지며, 벽·문·장애물에 닿는 발밑 판정은 그대로입니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'PlayerSizePercent', magnitude: 0.3, stack: { limit: 2 } },
      { type: 'BasicAttackDamagePercent', magnitude: 0.2 },
      { type: 'MaxHealthFlat', magnitude: 6 },
      { type: 'MoveSpeedPenaltyPercent', magnitude: 0.2 },
    ],
  },
  {
    id: 'artifact-ner-eldr-flag',
    name: '네르의 엘드르 깃발',
    description:
      '최대 HP가 1칸 증가합니다. 저학년 스킬을 3회 시전할 때마다 HP를 반 칸 회복합니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'MaxHealthFlat', magnitude: 2 },
      {
        type: 'HealOnLowerGradeSkillEveryN',
        magnitude: 1,
        integerAmount: 3,
        stack: {
          limit: 3,
          stepStartStack: 2,
          stepInterval: 1,
          stepCount: 2,
          integerAmountPerStep: -1,
        },
      },
    ],
  },
  {
    id: 'artifact-emergency-protection-belt',
    name: '긴급 보호 벨트',
    description:
      '새 전투가 시작되는 방에 들어갈 때마다 방어막을 반 칸 얻습니다. 방어막은 방마다 누적되며 현재 HP와 방어막의 합이 15칸이 되면 더 얻지 않습니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 7,
    effects: [
      {
        type: 'ShieldOnCombatRoomEntry',
        magnitude: 1,
        stack: {
          limit: 7,
          stepStartStack: 3,
          stepInterval: 2,
          stepCount: 3,
          magnitudePerStep: 1,
        },
      },
    ],
  },
  {
    id: 'artifact-pork-cutlet-hairpin',
    name: '돈까스 모양 머리핀',
    description: '최대 HP가 스택당 1칸 증가하고 그 1칸을 회복합니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'MaxHealthFlat', magnitude: 2 }],
  },
  {
    id: 'artifact-rim-scythe',
    name: '림의 낫',
    description:
      '공격력이 8% 증가합니다. 피해를 준 직후 적의 남은 HP가 최대 HP의 20% 이하면 즉시 처치합니다. 보스에게는 적용되지 않습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.08 },
      {
        type: 'ExecuteBelowHealth',
        magnitude: 0.2,
        stack: { limit: 16, magnitudePerStack: 0.02 },
      },
    ],
  },
  {
    id: 'artifact-explosive-muffin',
    name: '폭발 머핀',
    description:
      '치명타 확률이 5%p 증가합니다. 기본 공격이 8회 적중할 때마다 적중한 적의 위치에서 반경 1.5m에 공격력의 100% 피해를 주는 폭발이 일어납니다. 폭발은 적중 횟수에 포함되지 않습니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'CriticalChance', magnitude: 0.05 },
      {
        type: 'BasicAttackHitExplosion',
        magnitude: 1,
        integerAmount: 8,
        radius: 1.5,
        stack: {
          magnitudePerStack: 0.15,
          stepStartStack: 3,
          stepInterval: 2,
          stepCount: 7,
          integerAmountPerStep: -1,
        },
      },
    ],
  },
  {
    id: 'artifact-blazing-bow',
    name: '활활 불타활',
    description:
      '공격력이 스택당 3% 증가합니다. 기본 공격이 적중하면 20% 확률로 적에게 화상을 입히며, 2개째부터 하나당 확률이 3%p 오릅니다. 화상은 3초 동안 0.5초마다 공격력의 20%씩 피해를 주며 중첩되지 않고 지속 시간만 갱신됩니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.03 },
      {
        type: 'BasicAttackBurn',
        magnitude: 0.2,
        secondaryMagnitude: 0.2,
        intervalSeconds: 0.5,
        durationSeconds: 3,
        stack: { magnitudePerStack: 0.03 },
      },
    ],
  },
  {
    id: 'artifact-attatta-gun',
    name: '앗땃따건',
    description:
      '공격력이 스택당 3% 증가합니다. 기본 공격이 적중하면 20% 확률로 적을 감전시키며, 2개째부터 하나당 확률이 3%p 오릅니다. 감전은 2.5초 동안 이동속도를 10%씩 낮추며 4번까지 중첩되고, 보스에게는 절반만 적용됩니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.03 },
      {
        type: 'BasicAttackShock',
        magnitude: 0.2,
        secondaryMagnitude: 0.1,
        integerAmount: 4,
        durationSeconds: 2.5,
        stack: { magnitudePerStack: 0.03 },
      },
    ],
  },
  {
    id: 'artifact-beni-honey-pot',
    name: '베니의 꿀단지',
    description:
      '공격력이 스택당 3% 증가합니다. 기본 공격의 탄속이 20% 느려지며, 2개째부터 하나당 5%씩 곱으로 더 느려집니다. 기본 공격에 맞은 적은 2초 동안 이동속도가 20% 느려지고(2개째부터 하나당 3%p 증가), 다시 맞으면 시간이 갱신됩니다. 벌집에서만 얻을 수 있습니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.03 },
      {
        type: 'ProjectileSpeedFactor',
        magnitude: 0.8,
        secondaryMagnitude: 0.95,
      },
      {
        type: 'BasicAttackHoneySlow',
        magnitude: 0.2,
        durationSeconds: 2,
        stack: { magnitudePerStack: 0.03 },
      },
    ],
  },
  {
    id: 'artifact-atta-sword',
    name: '앗따검',
    description:
      '상태이상(중독·화상)의 틱 피해가 스택당 10%, 공격력이 스택당 5% 증가합니다. 스스로 상태이상을 부여하지는 않습니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'StatusTickDamagePercent', magnitude: 0.1 },
      { type: 'AttackDamagePercent', magnitude: 0.05 },
    ],
  },
  {
    id: 'artifact-burning-branch',
    name: '불타는 가지',
    description:
      '공격력이 3% 증가합니다. 화상에 걸린 적에게 주는 직접 피해가 25% 증가하고, 기본 공격이 적중하면 10% 확률로 화상(3초, 0.5초마다 공격력의 20%)을 입힙니다. 화상의 틱 피해에는 적용되지 않습니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.03 },
      {
        type: 'DirectDamagePercentVsBurning',
        magnitude: 0.25,
        stack: { magnitudePerStack: 0.05 },
      },
      {
        type: 'BasicAttackBurn',
        magnitude: 0.1,
        secondaryMagnitude: 0.2,
        intervalSeconds: 0.5,
        durationSeconds: 3,
        stack: { magnitudePerStack: 0.02 },
      },
    ],
  },
  {
    id: 'artifact-amelia-epad-classic',
    name: '아멜리아의 E-Pad 클래식',
    description:
      '스킬 피해가 8% 증가합니다. 감전된 적에게는 스킬 피해가 60% 더 증가하고, 기본 공격과 스킬의 치명타 확률과 치명타 피해가 33.61%p씩 증가합니다. 스스로 감전을 부여하지는 않습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'SkillDamagePercent', magnitude: 0.08 },
      {
        type: 'SkillDamagePercentVsShocked',
        magnitude: 0.6,
        stack: { magnitudePerStack: 0.1 },
      },
      {
        type: 'CriticalBonusVsShocked',
        magnitude: 0.3361,
        secondaryMagnitude: 0.3361,
        stack: { limit: 1 },
      },
    ],
  },
  {
    id: 'artifact-greed-ring',
    name: '탐욕의 반지',
    description:
      '치명타 피해가 스택당 30%p, 상태이상(중독·화상)의 틱 피해가 스택당 30% 증가합니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'CriticalDamage', magnitude: 0.3 },
      { type: 'StatusTickDamagePercent', magnitude: 0.3 },
    ],
  },
  {
    id: 'artifact-sylla-wind-arrow',
    name: '실라의 바람살',
    description:
      '공격속도가 스택당 15%, 이동속도가 5%, 기본 공격 탄속이 15% 증가합니다. 탄속이 늘면 사거리와 넉백도 함께 늘어납니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackSpeedPercent', magnitude: 0.15 },
      { type: 'MoveSpeedPercent', magnitude: 0.05 },
      { type: 'ProjectileSpeedPercent', magnitude: 0.15 },
    ],
  },
  {
    id: 'artifact-levi-dagger',
    name: '레비의 단도',
    description:
      '공격력이 8%, 이동속도가 3% 증가합니다. 모험당 1회, 사망에 이르는 피해를 무효화하고 5초 동안 무적이 됩니다. HP와 방어막은 피격 전 그대로이며, 효과를 쓴 뒤에도 능력치는 유지됩니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.08 },
      { type: 'MoveSpeedPercent', magnitude: 0.03 },
      {
        type: 'NegateLethalDamageOnce',
        durationSeconds: 5,
        stack: { limit: 1 },
      },
    ],
  },
  {
    id: 'artifact-shushushushuk-glove',
    name: '슈슈슈슉 글러브',
    description:
      '공격력이 8% 증가합니다. 적을 처치하면 5초 동안 중첩당 기본 공격 피해 5%, 공격속도 8%, 넉백 15%가 증가하며 3번까지 중첩되고 처치할 때마다 5초로 갱신됩니다. 5초가 지나면 모든 중첩이 사라지고 10초 동안은 다시 발동하지 않습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.08 },
      {
        type: 'KillFrenzy',
        magnitude: 0.05,
        secondaryMagnitude: 0.08,
        integerAmount: 3,
        intervalSeconds: 10,
        durationSeconds: 5,
        stack: { magnitudePerStack: 0.01, secondaryMagnitudePerStack: 0.02 },
      },
      {
        type: 'KillFrenzyKnockbackPercent',
        magnitude: 0.15,
        stack: { magnitudePerStack: 0.03 },
      },
    ],
  },
  {
    id: 'artifact-aisia-wallet',
    name: '아이시아의 지갑',
    description:
      '획득하면 골드를 100 얻고 엘리프 0~4개를 한 번 추첨해 얻습니다. 보유 한도 99를 넘는 골드는 버려집니다. 황금상자에서만 얻을 수 있습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [
      { type: 'GainGoldOnAcquire', magnitude: 100, stack: { limit: 1 } },
      // Elif-2 (docs/27 §3.2): one 0~4 permanent elif roll on pickup.
      { type: 'GainPermanentElifRollOnAcquire', stack: { limit: 1 } },
    ],
  },
  {
    id: 'artifact-kanta-top',
    name: '칸타의 팽이',
    description:
      '기본 공격 피해가 5% 감소합니다. 기본 공격 투사체가 적을 맞히면 반경 3.5m 안의 가장 가까운 다른 적에게 2회 튕깁니다. 다른 적으로 튕길 때마다 피해가 45% 줄고, 다른 적이 없으면 0.15초 뒤 같은 적을 다시 맞히며 그때마다 피해가 65% 줄어듭니다(곱연산).',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      {
        type: 'BounceBetweenEnemies',
        magnitude: 0.05,
        secondaryMagnitude: 0.35,
        integerAmount: 2,
        radius: 3.5,
        intervalSeconds: 0.15,
        scaleMultiplier: 0.55,
      },
    ],
  },
  {
    id: 'artifact-shasha-jar',
    name: '샤샤의 항아리',
    description:
      '기본 공격이 투사체 대신 물줄기가 됩니다. 물줄기는 공격 키를 누르고 있으면 공격 쿨다운마다 한 번씩 발사되어 벽이나 문까지 일직선으로 뻗고, 장애물을 타격하며 넘어가고, 줄기 위의 모든 적을 맞힙니다. 넉백은 투사체의 30%이며 사거리와 탄속 효과는 적용되지 않습니다. 물줄기는 화상을 입히지 않습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'WaterStreamAttack',
        magnitude: 0.2,
        secondaryMagnitude: 0.3,
        stack: { limit: 1 },
      },
    ],
  },
  // Power-1 (교주의 권능, contract 23 §9): held in the 권능 slot, charged by clearing combat or boss rooms.
  {
    id: 'active-poppin-star',
    name: '팝핀 스타',
    description:
      '교주의 권능. 게이지 2칸이 차면 쓸 수 있습니다. 방의 모든 적에게 공격력 100% 피해(보스가 아닌 적은 2배)를 주고, 맞힌 적 1명당 6초간 피해가 8% 증가합니다(최대 40%).',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'PowerRoomBlast',
        magnitude: 1,
        secondaryMagnitude: 0.08,
        integerAmount: 5,
        scaleMultiplier: 2,
        durationSeconds: 6,
      },
    ],
  },
  {
    id: 'active-security-blanket',
    name: '애착 담요',
    description:
      '교주의 권능. 게이지 3칸이 차면 쓸 수 있습니다. 12초간 받는 피해가 반 칸 줄어들고(최소 반 칸), 3초마다 HP를 반 칸 회복합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'PowerProtectiveBlanket',
        magnitude: 1,
        integerAmount: 1,
        intervalSeconds: 3,
        durationSeconds: 12,
      },
    ],
  },
  {
    id: 'active-divine-punishment',
    name: '찐짜천벌',
    description:
      '교주의 권능. 게이지 3칸이 차면 쓸 수 있습니다. 체력이 가장 높은 적 1명(보스 우선)에게 공격력 500% 번개를 떨어뜨리고 감전 4스택을 겁니다. 주변 적은 공격력 90% 피해와 감전 2스택을 받습니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'PowerSmite',
        magnitude: 5,
        secondaryMagnitude: 0.1,
        integerAmount: 4,
        durationSeconds: 2.5,
        radius: 1.5,
        scaleMultiplier: 0.9,
      },
    ],
  },
  {
    id: 'active-solar-plexus-strike',
    name: '명치 꽂기',
    description:
      '교주의 권능. 게이지 4칸이 차면 쓸 수 있습니다. 방의 모든 적을 3초간 기절시키고(보스 포함), 6초간 받는 피해를 50% 늘립니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      { type: 'PowerStunRoomEnemies', durationSeconds: 3 },
      {
        type: 'PowerRoomEnemyVulnerability',
        magnitude: 0.5,
        durationSeconds: 6,
      },
    ],
  },
  {
    id: 'active-freeloader-shield',
    name: '날먹보호막',
    description:
      '교주의 권능. 게이지 4칸이 차면 쓸 수 있습니다. 방어막 1칸을 얻고, 방어막이 남아 있는 동안 이동속도가 8% 증가합니다(HP·방어막 합 15칸 상한).',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      { type: 'PowerGainShield', magnitude: 2, secondaryMagnitude: 0.08 },
    ],
  },
  {
    id: 'active-sudden-acceleration',
    name: '급발진',
    description:
      '교주의 권능. 게이지 5칸이 차면 쓸 수 있습니다. 15초간 공격속도 60%·이동속도 20%가 증가하고 고학년 스킬 쿨타임이 40% 짧아지며, 사용 즉시 SP 1칸을 회복합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'PowerOverdrive',
        magnitude: 0.6,
        secondaryMagnitude: 0.2,
        scaleMultiplier: 0.4,
        durationSeconds: 15,
      },
      { type: 'PowerRestoreSP', integerAmount: 1 },
    ],
  },
  {
    id: 'jjangsem-pastel-light',
    name: '파스텔빛 소풍',
    description:
      '아직 클리어하지 않은 전투방·보스방에서 사용하면 18초 동안 2.5초마다 그 방의 모든 적에게 공격력의 100% 피해를 주고, 3초마다 하트 1칸을, 6초마다 SP 1칸을 회복합니다. 방을 클리어하거나 떠나면 끝납니다. 다이아몬드 상자에서만 얻을 수 있습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'CurrentRoomPulseDamage',
        magnitude: 1,
        intervalSeconds: 2.5,
        durationSeconds: 18,
      },
      {
        type: 'CurrentRoomPulseSP',
        integerAmount: 2,
        intervalSeconds: 6,
        durationSeconds: 18,
      },
      {
        type: 'CurrentRoomPulseHeal',
        integerAmount: 2,
        intervalSeconds: 3,
        durationSeconds: 18,
      },
    ],
  },
  {
    id: 'jjangsem-suspicious-potion',
    name: '수상한 물약',
    description:
      '아직 클리어하지 않은 전투방·보스방에서 사용하면 10초 동안 그 방의 적에게 받는 피해가 절반으로 줄어들고(하트 반 칸 단위 올림, 최소 반 칸), 그 방의 모든 적에게 중독 3중첩(10초 동안 1초마다 중첩당 공격력의 15% 피해)을 겁니다. 다이아몬드 상자에서만 얻을 수 있습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'CurrentRoomEnemyDamageReduction',
        magnitude: 0.5,
        durationSeconds: 10,
      },
      {
        type: 'CurrentRoomEnemyPoison',
        magnitude: 0.15,
        integerAmount: 3,
        intervalSeconds: 1,
        durationSeconds: 10,
      },
    ],
  },
  {
    id: 'jjangsem-thread-of-reason',
    name: '이성의 끈',
    description:
      '아직 클리어하지 않은 전투방·보스방에서 사용하면 그 방을 떠날 때까지 기본 공격·스킬·아티팩트 피해가 2배가 됩니다. 권능·상태이상·폭탄 피해는 제외됩니다. 다이아몬드 상자에서만 얻을 수 있습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'CurrentRoomDamageMultiplier', magnitude: 2 }],
  },
  {
    id: 'jjangsem-surprise-box',
    name: '깜짝상자',
    description:
      '사용하면 방의 무작위 적 2명(1명뿐이면 1명)을 2초 동안 기절시키고 최대 체력의 50%만큼 체력을 줄입니다. 보스는 최대 체력의 20%만큼 줄어들며, 이 효과로는 처치되지 않습니다. 적이 없으면 사용할 수 없습니다. 다이아몬드 상자에서만 얻을 수 있습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'StunAndCutRandomEnemies',
        magnitude: 0.5,
        secondaryMagnitude: 0.2,
        integerAmount: 2,
        durationSeconds: 2,
      },
    ],
  },
  {
    id: 'single-spell-netti-map',
    name: '네티의 보물 지도',
    description:
      '사용하면 현재 층의 모든 방을 미니맵에 공개하고 골드 5를 얻습니다. 비밀방은 위치만 표시되며 벽은 열리지 않습니다. 골드가 가득해도 사용할 수 있고 한도 99를 넘는 골드는 버려집니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      { type: 'RevealCurrentFloorMap' },
      { type: 'GainGold', integerAmount: 5 },
    ],
  },
  {
    id: 'single-spell-eshur-grimoire',
    name: '에슈르의 마도서',
    description:
      '아직 클리어하지 않은 전투방·보스방에서 사용하면 그 방에 있는 동안 기본 공격이 진행 방향 앞쪽 4m 안의 가장 가까운 적에게 유도됩니다(유도 계수 0.5, 초당 180° 회전). 같은 방에서 다시 쓰면 유도 계수가 더해지고, 방을 떠나면 해제됩니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 1,
    effects: [
      { type: 'CurrentRoomBasicAttackHoming', magnitude: 0.5, radius: 4 },
    ],
  },
  {
    id: 'single-spell-tig-challenge',
    name: '티그의 도전장',
    description:
      '사용하면 현재 층의 보스방 입구로 즉시 이동해 보스전을 시작합니다. 보스를 클리어한 뒤에도 이동할 수 있습니다. 전투 중인 방에서 쓰면 떠난 방은 처음부터 다시 시작하며, 보스방 안에서는 사용할 수 없습니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'TeleportToBossRoom' }],
  },
  {
    id: 'single-spell-goldi-invitation',
    name: '골디의 초대장',
    description:
      '사용하면 현재 층의 비밀방을 골디 상점으로 바꿉니다. 전투 중이거나, 비밀방이 없는 층이나 보상을 이미 받은 비밀방에서는 사용할 수 없습니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'TeleportToGoldiShop' }],
  },
  {
    id: 'single-spell-ellis-tarot-card',
    name: '앨리스의 타로카드',
    description:
      '사용하면 무작위 능력치 1~2개가 오르고, 30% 확률로 다른 능력치 1~2개가 내려갑니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'RandomStatShift' }],
  },
  // Pool-2: pure-stat artifacts stack without limit (maxStacks 0).
  {
    id: 'artifact-towel-headband',
    name: '수건 머리띠',
    description: '최대 HP가 스택당 반 칸 증가합니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'MaxHealthFlat', magnitude: 1 }],
  },
  {
    id: 'artifact-old-tree-dagger',
    name: '고목나무 비수',
    description: '치명타 확률이 스택당 2%p, 치명타 피해가 10%p 증가합니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'CriticalChance', magnitude: 0.02 },
      { type: 'CriticalDamage', magnitude: 0.1 },
    ],
  },
  {
    id: 'artifact-patched-staff',
    name: '덧댄 지팡이',
    description: '스킬 피해가 스택당 8% 증가합니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'SkillDamagePercent', magnitude: 0.08 }],
  },
  {
    id: 'artifact-mist-dagger',
    name: '안개 비수',
    description: '치명타 피해가 스택당 25%p 증가합니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'CriticalDamage', magnitude: 0.25 }],
  },
  {
    id: 'artifact-obsidian-shuriken',
    name: '흑요석 수리검',
    description: '치명타 피해가 스택당 10%p, 기본 공격 피해가 8% 증가합니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'CriticalDamage', magnitude: 0.1 },
      { type: 'BasicAttackDamagePercent', magnitude: 0.08 },
    ],
  },
  {
    id: 'artifact-fox-dagger',
    name: '여우 단검',
    description:
      '공격속도가 스택당 5%, 치명타 확률이 3%p, 공격력이 3% 증가합니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackSpeedPercent', magnitude: 0.05 },
      { type: 'CriticalChance', magnitude: 0.03 },
      { type: 'AttackDamagePercent', magnitude: 0.03 },
    ],
  },
  {
    id: 'artifact-combat-manual',
    name: '전투 지침서',
    description: '치명타 피해가 스택당 40%p 증가합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'CriticalDamage', magnitude: 0.4 }],
  },
  {
    id: 'artifact-jade-grimoire',
    name: '옥빛 마법서',
    description:
      '공격력이 스택당 5%, 치명타 확률이 3%p, 스킬 피해가 10% 증가합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.05 },
      { type: 'CriticalChance', magnitude: 0.03 },
      { type: 'SkillDamagePercent', magnitude: 0.1 },
    ],
  },
  {
    id: 'artifact-sharp-staff',
    name: '날카로운 지팡이',
    description:
      '공격력이 스택당 5%, 치명타 피해가 15%p, 스킬 피해가 10% 증가합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.05 },
      { type: 'CriticalDamage', magnitude: 0.15 },
      { type: 'SkillDamagePercent', magnitude: 0.1 },
    ],
  },
  {
    id: 'artifact-golden-crown',
    name: '황금 왕관',
    description:
      '치명타 확률이 스택당 4%p, 치명타 피해가 15%p, 스킬 피해가 12% 증가합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'CriticalChance', magnitude: 0.04 },
      { type: 'CriticalDamage', magnitude: 0.15 },
      { type: 'SkillDamagePercent', magnitude: 0.12 },
    ],
  },
  {
    id: 'artifact-belita-staff',
    name: '벨리타의 지팡이',
    description: '공격력이 스택당 20%, 치명타 피해가 15%p 증가합니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.2 },
      { type: 'CriticalDamage', magnitude: 0.15 },
    ],
  },
  {
    id: 'artifact-weighted-vest',
    name: '중량 조끼',
    description: '최대 HP가 스택당 1칸 증가하고 이동속도가 5% 감소합니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'MaxHealthFlat', magnitude: 2 },
      { type: 'MoveSpeedPenaltyPercent', magnitude: 0.05 },
    ],
  },
  {
    id: 'artifact-fairy-robe',
    name: '요정 로브',
    description: '최대 HP가 스택당 반 칸, 이동속도가 3% 증가합니다.',
    rarity: 'COMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'MaxHealthFlat', magnitude: 1 },
      { type: 'MoveSpeedPercent', magnitude: 0.03 },
    ],
  },
  {
    id: 'artifact-scale-armor',
    name: '비늘 갑옷',
    description: '최대 HP가 스택당 2칸 증가합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'MaxHealthFlat', magnitude: 4 }],
  },
  {
    id: 'artifact-jade-fountain-pen',
    name: '제이드의 비싼 만년필',
    description:
      '공격력이 스택당 5%, 공격속도가 5%, 스킬 피해가 10% 증가합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.05 },
      { type: 'AttackSpeedPercent', magnitude: 0.05 },
      { type: 'SkillDamagePercent', magnitude: 0.1 },
    ],
  },
  {
    id: 'artifact-shining-tiara',
    name: '찬란한 티아라',
    description:
      '최대 HP가 스택당 반 칸 증가하고, 방어막을 얻을 때마다 반 칸을 더 얻습니다.',
    rarity: 'UNCOMMON',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'MaxHealthFlat', magnitude: 1 },
      { type: 'ShieldGainBonus', magnitude: 1 },
    ],
  },
  {
    id: 'artifact-priest-censer',
    name: '제사장의 향로',
    description:
      '최대 HP가 스택당 1칸 증가하고, 방어막을 얻을 때마다 반 칸을 더 얻습니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'MaxHealthFlat', magnitude: 2 },
      { type: 'ShieldGainBonus', magnitude: 1 },
    ],
  },
  {
    id: 'artifact-blanchet-glass-bluebird',
    name: '블랑셰의 유리 파랑새',
    description:
      '고학년 스킬 피해가 스택당 100% 증가하고 기본 공격 피해가 30% 감소합니다(감소는 최대 80%).',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'UltimateDamagePercent', magnitude: 1 },
      { type: 'BasicAttackDamagePenaltyPercent', magnitude: 0.3 },
    ],
  },
  {
    id: 'artifact-mari-dynamite',
    name: '마리의 다이너마이트',
    description:
      '폭탄이 모두 더 강력한 마리의 다이너마이트로 바뀝니다. 터지면 불꽃이 튀어 추가 피해를 줍니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      {
        type: 'MariDynamite',
        magnitude: 60,
        secondaryMagnitude: 10,
        integerAmount: 3,
        radius: 2.75,
        stack: { limit: 1 },
      },
    ],
  },
  {
    id: 'artifact-magitech-battery',
    name: '마도공학배터리',
    description:
      '교주의 권능 게이지를 한 번 더 채울 수 있습니다. 권능을 쓰면 한 번 분량만 쓰고 과충전은 다음 게이지로 남습니다. 획득 시 권능을 1칸 충전합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 1,
    effects: [
      { type: 'PowerOvercharge', integerAmount: 1, stack: { limit: 1 } },
    ],
  },
  // Reroll-0 (plan 33 §3.5): rerolls the current room's rewards not yet taken.
  {
    id: 'single-spell-listy-game-controller',
    name: '리스티의 게임 컨트롤러',
    description:
      '현재 방에서 드롭을 포함한 획득 가능한 보상을 모두 다시 뽑습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'RerollCurrentRoomRewards' }],
  },
  // Magic-1 (plan 33 §3.6): rerolls or stacks the held artifacts. The changed artifacts are not Run records
  // (contract 23 §10).
  {
    id: 'jjangsem-rolet-magic-tool',
    name: '롤렛의 마술도구',
    description:
      '사용하면 50% 확률로 가진 아티팩트를 모두 새로 뽑거나, 모두 그중 무작위 하나로 바꿉니다. 아티팩트가 없으면 사용할 수 없습니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'ReplaceHeldArtifacts' }],
  },
  // FakeMagic-0 (plan 33 §3.8): a Run-long gamble on the seven basic stats, apart from the tarot card.
  {
    id: 'jjangsem-ellis-fake-magic',
    name: '앨리스의 가짜마법',
    description: '사용하면 기본 능력치가 무작위로 크게 바뀝니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'GambleBasicStats' }],
  },
  // Luck-1 (docs/34): luck artifacts with no stack limit. Rewards skip them until the account unlocks them (Unity
  // rule, Field-0); the catalog lists them so a Run that holds one saves.
  {
    id: 'artifact-ui-four-leaf-clover',
    name: '우이의 네잎클로버',
    description: '행운이 스택당 1 증가합니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [{ type: 'Luck', integerAmount: 1 }],
  },
  {
    id: 'artifact-faded-flower',
    name: '빛바랜 꽃',
    description:
      '공격력이 스택당 25%, 공격속도가 15%, 이동속도가 5% 증가하지만 행운이 1 감소합니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'AttackDamagePercent', magnitude: 0.25 },
      { type: 'AttackSpeedPercent', magnitude: 0.15 },
      { type: 'MoveSpeedPercent', magnitude: 0.05 },
      { type: 'Luck', integerAmount: -1 },
    ],
  },
  // Drone-0 (docs/plans/active/35 §2.2): one drone per stack up to three, then +3%p damage per drone each stack.
  // Elena's exclusive strength replaces the damage share and the interval.
  {
    id: 'artifact-elena-enhanced-drone',
    name: '엘레나의 강화드론',
    description:
      '드론이 주변을 돌며 2초마다(공격속도 적용) 가까운 적에게 공격력의 20% 투사체를 쏩니다. 중복 획득 시 드론이 1대 늘어납니다(최대 3대). 엘레나 전용: 1.5초마다 공격력의 30%로 쏩니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 0,
    effects: [
      {
        type: 'EnhancedDrone',
        magnitude: 0.2,
        secondaryMagnitude: 0.03,
        integerAmount: 3,
        intervalSeconds: 2,
      },
    ],
    exclusiveCharacterId: 'elena',
    exclusiveEffects: [
      { type: 'EnhancedDroneStrength', magnitude: 0.3, intervalSeconds: 1.5 },
    ],
  },
  // Shotgun-0 (docs/plans/active/35 §2.3): two shots of 80%; the volley costs ease with stacks, crit keeps adding.
  {
    id: 'artifact-elf-shotgun',
    name: '엘프식 산탄총',
    description:
      '기본 공격을 2발씩 쏘고 탄당 피해는 80%입니다. 공격속도가 30%, 탄속이 20% 느려집니다. 2개째에 공격속도 감소가 15%로, 3개째에 공격속도 감소가 사라지고 탄속 감소가 10%로 줄어듭니다. 치명타 확률이 스택당 4%p 증가합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'MultiShot', integerAmount: 1, stack: { limit: 1 } },
      { type: 'BasicShotDamageFactor', magnitude: 0.8, stack: { limit: 1 } },
      {
        type: 'AttackSpeedFactor',
        magnitude: 0.7,
        stack: { limit: 3, magnitudePerStack: 0.15 },
      },
      {
        type: 'ProjectileSpeedFactor',
        magnitude: 0.8,
        secondaryMagnitude: 1,
        stack: {
          limit: 3,
          stepStartStack: 3,
          stepInterval: 1,
          stepCount: 1,
          magnitudePerStep: 0.1,
        },
      },
      { type: 'CriticalChance', magnitude: 0.04 },
    ],
  },
  // Pistol-0 (docs/plans/active/35 §2.4): one pierce, faster shots and critical damage. No debuff.
  {
    id: 'artifact-sist-pistol',
    name: '시스트의 권총',
    description:
      '기본 공격이 적 1명을 관통합니다(중복 획득해도 1명). 탄속이 스택당 10%, 치명타 피해가 스택당 25%p 증가합니다.',
    rarity: 'RARE',
    isActive: true,
    maxStacks: 0,
    effects: [
      { type: 'Pierce', integerAmount: 1, stack: { limit: 1 } },
      { type: 'ProjectileSpeedPercent', magnitude: 0.1 },
      { type: 'CriticalDamage', magnitude: 0.25 },
    ],
  },
  // Luck-2 (docs/34): luck until the room is left; +1 at 0 or more, a negative luck flips its sign.
  {
    id: 'single-spell-be-happy',
    name: '행복해져라~',
    description:
      '사용하면 현재 방에서 행운이 1 증가하고, 행운이 음수면 양수로 뒤집힙니다. 방을 나가면 해제됩니다.',
    rarity: 'EPIC',
    isActive: true,
    maxStacks: 1,
    effects: [{ type: 'CurrentRoomLuckBoost', integerAmount: 1 }],
  },
  {
    id: 'item-06',
    name: '다중 투사체',
    description:
      '발사되는 투사체 수가 증가합니다. Phase G 보상 풀에서는 제외됩니다.',
    rarity: 'RARE',
    isActive: false,
    maxStacks: 2,
    effects: [{ type: 'MultiShot', integerAmount: 1 }],
  },
  ...[
    ['item-05', '투사체 크기 강화', '투사체 크기가 증가합니다.'],
    ['item-07', '공격 범위 강화', '공격 범위가 증가합니다.'],
    ['item-09', '피격 반격', '피격 시 반격 효과가 발생합니다.'],
    ['item-10', '추가 공격', '특정 조건에서 추가 공격이 발생합니다.'],
  ].map(([id, name, description]) => ({
    id,
    name,
    description,
    rarity: id === 'item-10' ? ('EPIC' as const) : ('COMMON' as const),
    isActive: false,
    maxStacks: 1,
    effects: [],
  })),
] satisfies readonly ItemCatalogEntry[];
