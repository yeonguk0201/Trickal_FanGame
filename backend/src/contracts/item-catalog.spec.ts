import { ITEM_CATALOG, type ItemCatalogEntry } from './item-catalog';

describe('Item catalog', () => {
  it('preserves the Phase G IDs and adds the first six Week 16 stable IDs', () => {
    const active = ITEM_CATALOG.filter((item) => item.isActive);

    expect(active.map((item) => item.id)).toEqual([
      'item-01',
      'item-12',
      'item-04',
      'item-14',
      'item-02',
      'item-03',
      'item-08',
      'item-15',
      'item-11',
      'item-13',
      'spell-catch-that-one',
      'spell-final-sprint',
      'spell-afterimage',
      'artifact-life-gem',
      'artifact-30kg-kettlebell',
      'artifact-clear-weather-card',
      'single-spell-aroma-therapy',
      'single-spell-meditation-time',
      'single-spell-catch-that-one',
      'single-spell-afterimage',
      'single-spell-final-sprint',
      'single-spell-armor-festival-invitation',
      'single-spell-amelia-love-letter',
      'single-spell-random-coin',
      'single-spell-decisive-strike',
      'single-spell-membership-card',
      'artifact-sist-fake-wings',
      'jjangsem-bigwood-fruit',
      'jjangsem-melune-card',
      'artifact-kanna-cannon',
      'artifact-bibi-snot',
      'artifact-giant-potion',
      'artifact-ner-eldr-flag',
      'artifact-emergency-protection-belt',
      'artifact-pork-cutlet-hairpin',
      'artifact-rim-scythe',
      'artifact-explosive-muffin',
      'artifact-blazing-bow',
      'artifact-attatta-gun',
      'artifact-beni-honey-pot',
      'artifact-atta-sword',
      'artifact-burning-branch',
      'artifact-amelia-epad-classic',
      'artifact-greed-ring',
      'artifact-sylla-wind-arrow',
      'artifact-levi-dagger',
      'artifact-shushushushuk-glove',
      'artifact-aisia-wallet',
      'artifact-kanta-top',
      'artifact-shasha-jar',
      'active-poppin-star',
      'active-security-blanket',
      'active-divine-punishment',
      'active-solar-plexus-strike',
      'active-freeloader-shield',
      'active-sudden-acceleration',
      'jjangsem-pastel-light',
      'jjangsem-suspicious-potion',
      'jjangsem-thread-of-reason',
      'jjangsem-surprise-box',
      'single-spell-netti-map',
      'single-spell-eshur-grimoire',
      'single-spell-tig-challenge',
      'single-spell-goldi-invitation',
      'single-spell-ellis-tarot-card',
      'artifact-towel-headband',
      'artifact-old-tree-dagger',
      'artifact-patched-staff',
      'artifact-mist-dagger',
      'artifact-obsidian-shuriken',
      'artifact-fox-dagger',
      'artifact-combat-manual',
      'artifact-jade-grimoire',
      'artifact-sharp-staff',
      'artifact-golden-crown',
      'artifact-belita-staff',
      'artifact-weighted-vest',
      'artifact-fairy-robe',
      'artifact-scale-armor',
      'artifact-jade-fountain-pen',
      'artifact-shining-tiara',
      'artifact-priest-censer',
      'artifact-blanchet-glass-bluebird',
      'artifact-mari-dynamite',
      'artifact-magitech-battery',
      'single-spell-listy-game-controller',
      'jjangsem-rolet-magic-tool',
      'jjangsem-ellis-fake-magic',
      'artifact-ui-four-leaf-clover',
      'artifact-faded-flower',
      'artifact-elena-enhanced-drone',
      'artifact-elf-shotgun',
      'artifact-sist-pistol',
      'single-spell-be-happy',
    ]);
    expect(active.map((item) => item.rarity)).toEqual([
      'COMMON',
      'COMMON',
      'UNCOMMON',
      'UNCOMMON',
      'RARE',
      'RARE',
      'RARE',
      'EPIC',
      'EPIC',
      'EPIC',
      'UNCOMMON',
      'RARE',
      'UNCOMMON',
      'RARE',
      'RARE',
      'EPIC',
      'UNCOMMON',
      'UNCOMMON',
      'UNCOMMON',
      'UNCOMMON',
      'RARE',
      'COMMON',
      'COMMON',
      'COMMON',
      'UNCOMMON',
      'EPIC',
      'EPIC',
      'EPIC',
      'EPIC',
      'RARE',
      'RARE',
      'EPIC',
      'EPIC',
      'RARE',
      'UNCOMMON',
      'EPIC',
      'RARE',
      'UNCOMMON',
      'UNCOMMON',
      'UNCOMMON',
      'UNCOMMON',
      'UNCOMMON',
      'EPIC',
      'UNCOMMON',
      'EPIC',
      'EPIC',
      'EPIC',
      'EPIC',
      'EPIC',
      'EPIC',
      'RARE',
      'RARE',
      'RARE',
      'RARE',
      'RARE',
      'RARE',
      'EPIC',
      'EPIC',
      'EPIC',
      'EPIC',
      'RARE',
      'UNCOMMON',
      'RARE',
      'RARE',
      'RARE',
      'COMMON',
      'COMMON',
      'COMMON',
      'UNCOMMON',
      'UNCOMMON',
      'UNCOMMON',
      'RARE',
      'RARE',
      'RARE',
      'RARE',
      'EPIC',
      'COMMON',
      'COMMON',
      'RARE',
      'RARE',
      'UNCOMMON',
      'RARE',
      'EPIC',
      'RARE',
      'RARE',
      'EPIC',
      'EPIC',
      'EPIC',
      'EPIC',
      'EPIC',
      'EPIC',
      'RARE',
      'RARE',
      'EPIC',
    ]);
    expect(new Set(active.map((item) => item.id)).size).toBe(94);
    expect(
      // Stack-0: for artifacts maxStacks is the effect cap (0 = some effect always grows).
      active.every((item) => item.maxStacks >= 0 && item.effects.length > 0),
    ).toBe(true);
  });

  it('preserves item-06 as inactive multi-shot data and uses item-15 for the telescope', () => {
    expect(ITEM_CATALOG.find((item) => item.id === 'item-06')).toMatchObject({
      name: '다중 투사체',
      isActive: false,
      effects: [{ type: 'MultiShot', integerAmount: 1 }],
    });
    expect(ITEM_CATALOG.find((item) => item.id === 'item-15')).toMatchObject({
      name: '장난감 망원경',
      isActive: true,
      maxStacks: 0,
    });
    expect(
      ITEM_CATALOG.find((item) => item.id === 'item-15')?.effects[2],
    ).toEqual({
      type: 'ProjectileLifetimePercent',
      magnitude: 0.3,
      stack: { limit: 1 },
    });
  });

  it('stores every required compound and conditional parameter explicitly', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'item-02')?.effects,
    ).toHaveLength(2);
    expect(
      // Passive-5: the pierce and the three-way SplitAfterPierce became one four-way SplitOnHit.
      // Exclusive-0: attack, move speed and a bonus against poisoned, burning or shocked enemies joined it.
      ITEM_CATALOG.find((item) => item.id === 'item-11')?.effects,
    ).toEqual([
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
    ]);
  });

  it('keeps the Erpin staff projectiles as an Erpin-exclusive effect (Exclusive-0)', () => {
    const staff: ItemCatalogEntry | undefined = ITEM_CATALOG.find(
      (item) => item.id === 'item-13',
    );
    expect(staff?.effects).toEqual([
      { type: 'AttackDamagePercent', magnitude: 0.05 },
      { type: 'MaxSP', integerAmount: 1, stack: { limit: 1 } },
      {
        type: 'UltimateCooldownReductionPercent',
        magnitude: 0.08,
        stack: { limit: 30, magnitudePerStack: 0.03 },
      },
    ]);
    expect(staff?.exclusiveCharacterId).toBe('erpin');
    expect(staff?.exclusiveEffects).toEqual([
      {
        type: 'SkillProjectileBonusAtSP',
        healthThreshold: 1,
        integerAmount: 2,
        stack: { limit: 1 },
      },
    ]);
    const exclusive: readonly ItemCatalogEntry[] = (
      ITEM_CATALOG as readonly ItemCatalogEntry[]
    ).filter((item) => item.exclusiveEffects !== undefined);
    for (const item of exclusive) {
      expect(item.exclusiveCharacterId).toBeTruthy();
      expect(item.exclusiveEffects?.length).toBeGreaterThan(0);
    }
  });

  it('uses half-heart units and HP-3 effects for balloon armor, pillow, and mask', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'item-02')?.effects[0],
    ).toEqual({ type: 'MaxHealthFlat', magnitude: 2 });
    expect(ITEM_CATALOG.find((item) => item.id === 'item-08')).toMatchObject({
      maxStacks: 6,
      effects: [{ type: 'HealOnKillEveryN', magnitude: 1, integerAmount: 6 }],
    });
    expect(ITEM_CATALOG.find((item) => item.id === 'item-14')).toMatchObject({
      maxStacks: 0,
      effects: [
        {
          type: 'AttackDamageAura',
          magnitude: 0.2,
          radius: 2.5,
          intervalSeconds: 1,
        },
      ],
    });
  });

  it('matches the first Week 16 spell and artifact contracts', () => {
    expect(
      ITEM_CATALOG.filter(
        (item) =>
          item.id.startsWith('spell-') || item.id.startsWith('artifact-'),
      ),
    ).toMatchObject([
      {
        id: 'spell-catch-that-one',
        rarity: 'UNCOMMON',
        maxStacks: 1,
        effects: [
          { type: 'NextCombatRoomAttackDamagePercent', magnitude: 0.1 },
        ],
      },
      {
        id: 'spell-final-sprint',
        rarity: 'RARE',
        maxStacks: 1,
        effects: [
          { type: 'BossRoomAttackSpeedPercent', magnitude: 0.3 },
          { type: 'BossRoomMoveSpeedPercent', magnitude: 0.05 },
        ],
      },
      {
        id: 'spell-afterimage',
        rarity: 'UNCOMMON',
        maxStacks: 3,
        effects: [
          { type: 'MoveSpeedPercent', magnitude: 0.1 },
          { type: 'AttackSpeedPercent', magnitude: 0.05 },
        ],
      },
      {
        id: 'artifact-life-gem',
        rarity: 'RARE',
        maxStacks: 12,
      },
      {
        id: 'artifact-30kg-kettlebell',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-clear-weather-card',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-sist-fake-wings',
        rarity: 'EPIC',
        maxStacks: 1,
      },
      {
        id: 'artifact-kanna-cannon',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-bibi-snot',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-giant-potion',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-ner-eldr-flag',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-emergency-protection-belt',
        rarity: 'RARE',
        maxStacks: 7,
      },
      {
        id: 'artifact-pork-cutlet-hairpin',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-rim-scythe',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-explosive-muffin',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-blazing-bow',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-attatta-gun',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-beni-honey-pot',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-atta-sword',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-burning-branch',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-amelia-epad-classic',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-greed-ring',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-sylla-wind-arrow',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-levi-dagger',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-shushushushuk-glove',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-aisia-wallet',
        rarity: 'EPIC',
        maxStacks: 1,
      },
      {
        id: 'artifact-kanta-top',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-shasha-jar',
        rarity: 'EPIC',
        maxStacks: 1,
      },
      {
        id: 'artifact-towel-headband',
        rarity: 'COMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-old-tree-dagger',
        rarity: 'COMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-patched-staff',
        rarity: 'COMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-mist-dagger',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-obsidian-shuriken',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-fox-dagger',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-combat-manual',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-jade-grimoire',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-sharp-staff',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-golden-crown',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-belita-staff',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-weighted-vest',
        rarity: 'COMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-fairy-robe',
        rarity: 'COMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-scale-armor',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-jade-fountain-pen',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-shining-tiara',
        rarity: 'UNCOMMON',
        maxStacks: 0,
      },
      {
        id: 'artifact-priest-censer',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-blanchet-glass-bluebird',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-mari-dynamite',
        rarity: 'RARE',
        maxStacks: 1,
      },
      {
        id: 'artifact-magitech-battery',
        rarity: 'RARE',
        maxStacks: 1,
      },
      {
        id: 'artifact-ui-four-leaf-clover',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-faded-flower',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-elena-enhanced-drone',
        rarity: 'EPIC',
        maxStacks: 0,
      },
      {
        id: 'artifact-elf-shotgun',
        rarity: 'RARE',
        maxStacks: 0,
      },
      {
        id: 'artifact-sist-pistol',
        rarity: 'RARE',
        maxStacks: 0,
      },
    ]);
  });

  it('adds the four Jjangsem-2 jjangsem spells', () => {
    const jjangsem = ITEM_CATALOG.filter((item) =>
      item.id.startsWith('jjangsem-'),
    );
    expect(jjangsem.map((item) => item.id)).toEqual([
      'jjangsem-bigwood-fruit',
      'jjangsem-melune-card',
      'jjangsem-pastel-light',
      'jjangsem-suspicious-potion',
      'jjangsem-thread-of-reason',
      'jjangsem-surprise-box',
      // Magic-1 (2026-12-02).
      'jjangsem-rolet-magic-tool',
      // FakeMagic-0 (2026-12-03).
      'jjangsem-ellis-fake-magic',
    ]);
    expect(
      jjangsem.every(
        (item) =>
          item.rarity === 'EPIC' && item.isActive && item.maxStacks === 1,
      ),
    ).toBe(true);
    expect(
      ITEM_CATALOG.find((item) => item.id === 'jjangsem-pastel-light'),
    ).toMatchObject({
      name: '파스텔빛 소풍',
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
    });
    expect(
      ITEM_CATALOG.find((item) => item.id === 'jjangsem-suspicious-potion'),
    ).toMatchObject({
      name: '수상한 물약',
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
    });
    expect(
      ITEM_CATALOG.find((item) => item.id === 'jjangsem-thread-of-reason'),
    ).toMatchObject({
      name: '이성의 끈',
      effects: [{ type: 'CurrentRoomDamageMultiplier', magnitude: 2 }],
    });
    expect(
      ITEM_CATALOG.find((item) => item.id === 'jjangsem-surprise-box'),
    ).toMatchObject({
      name: '깜짝상자',
      effects: [
        {
          type: 'StunAndCutRandomEnemies',
          magnitude: 0.5,
          secondaryMagnitude: 0.2,
          integerAmount: 2,
          durationSeconds: 2,
        },
      ],
    });
  });

  it('matches the Power-1 active power contracts', () => {
    const powers = ITEM_CATALOG.filter((item) => item.id.startsWith('active-'));
    expect(powers.map((item) => item.id)).toEqual([
      'active-poppin-star',
      'active-security-blanket',
      'active-divine-punishment',
      'active-solar-plexus-strike',
      'active-freeloader-shield',
      'active-sudden-acceleration',
    ]);
    expect(
      powers.every(
        (item) =>
          item.rarity === 'RARE' &&
          item.isActive &&
          item.maxStacks === 1 &&
          item.effects.every((effect) => effect.type.startsWith('Power')),
      ),
    ).toBe(true);
    expect(
      ITEM_CATALOG.find((item) => item.id === 'active-solar-plexus-strike')
        ?.effects,
    ).toEqual([
      { type: 'PowerStunRoomEnemies', durationSeconds: 3 },
      {
        type: 'PowerRoomEnemyVulnerability',
        magnitude: 0.5,
        durationSeconds: 6,
      },
    ]);
    expect(
      ITEM_CATALOG.find((item) => item.id === 'active-sudden-acceleration')
        ?.effects,
    ).toEqual([
      {
        type: 'PowerOverdrive',
        magnitude: 0.6,
        secondaryMagnitude: 0.2,
        scaleMultiplier: 0.4,
        durationSeconds: 15,
      },
      { type: 'PowerRestoreSP', integerAmount: 1 },
    ]);
  });

  it('matches the single-use spell contracts', () => {
    expect(
      ITEM_CATALOG.filter((item) => item.id.startsWith('single-spell-')),
    ).toMatchObject([
      {
        id: 'single-spell-aroma-therapy',
        name: '아로마 테라피',
        rarity: 'UNCOMMON',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'RestoreAllSPWithOvercharge', integerAmount: 1 }],
      },
      {
        id: 'single-spell-meditation-time',
        name: '명상의 시간',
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
        rarity: 'UNCOMMON',
        isActive: true,
        maxStacks: 1,
        effects: [
          { type: 'CurrentRoomBasicAttackDamagePercent', magnitude: 0.1 },
        ],
      },
      {
        id: 'single-spell-afterimage',
        name: '그건 내 잔상',
        rarity: 'UNCOMMON',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'EscapeToFloorStartRoom' }],
      },
      {
        id: 'single-spell-final-sprint',
        name: '막판 스퍼트',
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
        rarity: 'COMMON',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'GainShield', magnitude: 4 }],
      },
      {
        id: 'single-spell-amelia-love-letter',
        name: '아멜리아의 러브레터',
        rarity: 'COMMON',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'SpawnHealthPickups', integerAmount: 2 }],
      },
      {
        id: 'single-spell-random-coin',
        name: '랜덤코인',
        rarity: 'COMMON',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'GainRandomGold', integerAmount: 2, magnitude: 10 }],
      },
      {
        id: 'single-spell-decisive-strike',
        name: '회심의 일격',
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
        rarity: 'EPIC',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'FreeCurrentShopOffers' }],
      },
      {
        id: 'single-spell-netti-map',
        name: '네티의 보물 지도',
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
        rarity: 'RARE',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'TeleportToBossRoom' }],
      },
      {
        id: 'single-spell-goldi-invitation',
        name: '골디의 초대장',
        rarity: 'RARE',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'TeleportToGoldiShop' }],
      },
      {
        id: 'single-spell-ellis-tarot-card',
        name: '앨리스의 타로카드',
        rarity: 'RARE',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'RandomStatShift' }],
      },
      {
        id: 'single-spell-listy-game-controller',
        name: '리스티의 게임 컨트롤러',
        rarity: 'EPIC',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'RerollCurrentRoomRewards' }],
      },
      {
        id: 'single-spell-be-happy',
        name: '행복해져라~',
        rarity: 'EPIC',
        isActive: true,
        maxStacks: 1,
        effects: [{ type: 'CurrentRoomLuckBoost', integerAmount: 1 }],
      },
    ]);
  });

  it('adds the golden chest exclusive fake wings as a flight artifact (Flight-0)', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-sist-fake-wings'),
    ).toMatchObject({
      name: '시스트의 가짜 날개',
      rarity: 'EPIC',
      isActive: true,
      maxStacks: 1,
      effects: [{ type: 'Flight' }],
    });
  });

  it('adds the first jjangsem spell, the bigwood fruit (Jjangsem-0)', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'jjangsem-bigwood-fruit'),
    ).toMatchObject({
      name: '빅우드의 열매',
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
    });
  });

  it('adds the melune card jjangsem spell (Jjangsem-1)', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'jjangsem-melune-card'),
    ).toMatchObject({
      name: '멜룬카드',
      rarity: 'EPIC',
      isActive: true,
      maxStacks: 1,
      effects: [{ type: 'DuplicateRoomChestsAndPickups' }],
    });
  });

  it('adds the cannon and the snot as attack modifier artifacts (Passive-1)', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-kanna-cannon'),
    ).toMatchObject({
      name: '칸나의 대포',
      rarity: 'RARE',
      isActive: true,
      maxStacks: 0,
      effects: [{ type: 'ProjectileSizePercent', magnitude: 0.5 }],
    });
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-bibi-snot'),
    ).toMatchObject({
      name: '비비의 수은',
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
        },
      ],
    });
    // The legacy inactive item-05 (shot size) keeps its ID; the cannon does not reuse it.
    expect(ITEM_CATALOG.find((item) => item.id === 'item-05')).toMatchObject({
      isActive: false,
    });
  });

  it('adds the giant potion as a body size artifact (Passive-2)', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-giant-potion'),
    ).toMatchObject({
      name: '거대화 물약',
      rarity: 'EPIC',
      isActive: true,
      maxStacks: 0,
      effects: [
        { type: 'PlayerSizePercent', magnitude: 0.3 },
        { type: 'BasicAttackDamagePercent', magnitude: 0.2 },
        { type: 'MaxHealthFlat', magnitude: 6 },
        { type: 'MoveSpeedPenaltyPercent', magnitude: 0.2 },
      ],
    });
  });

  it('adds the 14 confirmed artifacts with their status and trigger effects (Artifact-2)', () => {
    const effectsOf = (id: string) =>
      ITEM_CATALOG.find((item) => item.id === id)?.effects;

    expect(effectsOf('artifact-ner-eldr-flag')).toMatchObject([
      { type: 'MaxHealthFlat', magnitude: 2 },
      { type: 'HealOnLowerGradeSkillEveryN', magnitude: 1, integerAmount: 3 },
    ]);
    expect(effectsOf('artifact-emergency-protection-belt')).toMatchObject([
      { type: 'ShieldOnCombatRoomEntry', magnitude: 1 },
    ]);
    expect(effectsOf('artifact-pork-cutlet-hairpin')).toMatchObject([
      { type: 'MaxHealthFlat', magnitude: 2 },
    ]);
    expect(effectsOf('artifact-rim-scythe')).toMatchObject([
      { type: 'AttackDamagePercent', magnitude: 0.08 },
      { type: 'ExecuteBelowHealth', magnitude: 0.2 },
    ]);
    expect(effectsOf('artifact-explosive-muffin')).toMatchObject([
      { type: 'CriticalChance', magnitude: 0.05 },
      {
        type: 'BasicAttackHitExplosion',
        magnitude: 1,
        integerAmount: 8,
        radius: 1.5,
      },
    ]);
    const burn = {
      type: 'BasicAttackBurn',
      secondaryMagnitude: 0.2,
      intervalSeconds: 0.5,
      durationSeconds: 3,
    };
    expect(effectsOf('artifact-blazing-bow')).toMatchObject([
      { type: 'AttackDamagePercent', magnitude: 0.03 },
      { ...burn, magnitude: 0.2 },
    ]);
    expect(effectsOf('artifact-attatta-gun')).toMatchObject([
      { type: 'AttackDamagePercent', magnitude: 0.03 },
      {
        type: 'BasicAttackShock',
        magnitude: 0.2,
        secondaryMagnitude: 0.1,
        integerAmount: 4,
        durationSeconds: 2.5,
      },
    ]);
    expect(effectsOf('artifact-beni-honey-pot')).toMatchObject([
      { type: 'AttackDamagePercent', magnitude: 0.03 },
      {
        type: 'ProjectileSpeedFactor',
        magnitude: 0.8,
        secondaryMagnitude: 0.95,
      },
      {
        type: 'BasicAttackHoneySlow',
        magnitude: 0.3,
        durationSeconds: 2,
        stack: { magnitudePerStack: 0.03 },
      },
    ]);
    expect(effectsOf('artifact-atta-sword')).toMatchObject([
      { type: 'StatusTickDamagePercent', magnitude: 0.1 },
      { type: 'AttackDamagePercent', magnitude: 0.05 },
    ]);
    expect(effectsOf('artifact-burning-branch')).toMatchObject([
      { type: 'AttackDamagePercent', magnitude: 0.03 },
      { type: 'DirectDamagePercentVsBurning', magnitude: 0.25 },
      { ...burn, magnitude: 0.1 },
    ]);
    expect(effectsOf('artifact-amelia-epad-classic')).toMatchObject([
      { type: 'SkillDamagePercent', magnitude: 0.08 },
      { type: 'SkillDamagePercentVsShocked', magnitude: 0.6 },
      {
        type: 'CriticalBonusVsShocked',
        magnitude: 0.3361,
        secondaryMagnitude: 0.3361,
      },
    ]);
    expect(effectsOf('artifact-greed-ring')).toMatchObject([
      { type: 'CriticalDamage', magnitude: 0.3 },
      { type: 'StatusTickDamagePercent', magnitude: 0.3 },
    ]);
    expect(effectsOf('artifact-sylla-wind-arrow')).toMatchObject([
      { type: 'AttackSpeedPercent', magnitude: 0.15 },
      { type: 'MoveSpeedPercent', magnitude: 0.05 },
      { type: 'ProjectileSpeedPercent', magnitude: 0.15 },
    ]);
    expect(effectsOf('artifact-levi-dagger')).toMatchObject([
      { type: 'AttackDamagePercent', magnitude: 0.08 },
      { type: 'MoveSpeedPercent', magnitude: 0.03 },
      { type: 'NegateLethalDamageOnce', durationSeconds: 5 },
    ]);
    expect(effectsOf('artifact-shushushushuk-glove')).toMatchObject([
      { type: 'AttackDamagePercent', magnitude: 0.08 },
      {
        type: 'KillFrenzy',
        magnitude: 0.05,
        secondaryMagnitude: 0.08,
        integerAmount: 3,
        intervalSeconds: 10,
        durationSeconds: 5,
      },
      { type: 'KillFrenzyKnockbackPercent', magnitude: 0.15 },
    ]);
  });

  it('adds the wallet, the top and the jar (Artifact-3, Passive-3, Passive-4)', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-aisia-wallet'),
    ).toMatchObject({
      name: '아이시아의 지갑',
      effects: [
        { type: 'GainGoldOnAcquire', magnitude: 100 },
        { type: 'GainPermanentElifRollOnAcquire' },
      ],
    });
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-kanta-top'),
    ).toMatchObject({
      name: '칸타의 팽이',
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
    });
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-shasha-jar'),
    ).toMatchObject({
      name: '샤샤의 항아리',
      effects: [
        { type: 'WaterStreamAttack', magnitude: 0.2, secondaryMagnitude: 0.3 },
      ],
    });
  });

  it('lifts the stack limit of the six original pure-stat artifacts (Pool-1)', () => {
    expect(
      ITEM_CATALOG.filter((item) =>
        [
          'item-01',
          'item-12',
          'item-04',
          'artifact-pork-cutlet-hairpin',
          'artifact-sylla-wind-arrow',
          'artifact-kanna-cannon',
        ].includes(item.id),
      ).map((item) => item.maxStacks),
    ).toEqual([0, 0, 0, 0, 0, 0]);
  });

  it('adds the eighteen pure-stat artifacts with no stack limit (Pool-2)', () => {
    const effectsOf = (id: string) =>
      ITEM_CATALOG.find((item) => item.id === id)?.effects;

    expect(
      ITEM_CATALOG.filter((item) =>
        [
          'artifact-towel-headband',
          'artifact-old-tree-dagger',
          'artifact-patched-staff',
          'artifact-mist-dagger',
          'artifact-obsidian-shuriken',
          'artifact-fox-dagger',
          'artifact-combat-manual',
          'artifact-jade-grimoire',
          'artifact-sharp-staff',
          'artifact-golden-crown',
          'artifact-belita-staff',
          'artifact-weighted-vest',
          'artifact-fairy-robe',
          'artifact-scale-armor',
          'artifact-jade-fountain-pen',
          'artifact-shining-tiara',
          'artifact-priest-censer',
          'artifact-blanchet-glass-bluebird',
        ].includes(item.id),
      ).every((item) => item.isActive && item.maxStacks === 0),
    ).toBe(true);
    expect(effectsOf('artifact-towel-headband')).toEqual([
      { type: 'MaxHealthFlat', magnitude: 1 },
    ]);
    expect(effectsOf('artifact-old-tree-dagger')).toEqual([
      { type: 'CriticalChance', magnitude: 0.02 },
      { type: 'CriticalDamage', magnitude: 0.1 },
    ]);
    expect(effectsOf('artifact-patched-staff')).toEqual([
      { type: 'SkillDamagePercent', magnitude: 0.08 },
    ]);
    expect(effectsOf('artifact-mist-dagger')).toEqual([
      { type: 'CriticalDamage', magnitude: 0.25 },
    ]);
    expect(effectsOf('artifact-obsidian-shuriken')).toEqual([
      { type: 'CriticalDamage', magnitude: 0.1 },
      { type: 'BasicAttackDamagePercent', magnitude: 0.08 },
    ]);
    expect(effectsOf('artifact-fox-dagger')).toEqual([
      { type: 'AttackSpeedPercent', magnitude: 0.05 },
      { type: 'CriticalChance', magnitude: 0.03 },
      { type: 'AttackDamagePercent', magnitude: 0.03 },
    ]);
    expect(effectsOf('artifact-combat-manual')).toEqual([
      { type: 'CriticalDamage', magnitude: 0.4 },
    ]);
    expect(effectsOf('artifact-jade-grimoire')).toEqual([
      { type: 'AttackDamagePercent', magnitude: 0.05 },
      { type: 'CriticalChance', magnitude: 0.03 },
      { type: 'SkillDamagePercent', magnitude: 0.1 },
    ]);
    expect(effectsOf('artifact-sharp-staff')).toEqual([
      { type: 'AttackDamagePercent', magnitude: 0.05 },
      { type: 'CriticalDamage', magnitude: 0.15 },
      { type: 'SkillDamagePercent', magnitude: 0.1 },
    ]);
    expect(effectsOf('artifact-golden-crown')).toEqual([
      { type: 'CriticalChance', magnitude: 0.04 },
      { type: 'CriticalDamage', magnitude: 0.15 },
      { type: 'SkillDamagePercent', magnitude: 0.12 },
    ]);
    expect(effectsOf('artifact-belita-staff')).toEqual([
      { type: 'AttackDamagePercent', magnitude: 0.2 },
      { type: 'CriticalDamage', magnitude: 0.15 },
    ]);
    expect(effectsOf('artifact-weighted-vest')).toEqual([
      { type: 'MaxHealthFlat', magnitude: 2 },
      { type: 'MoveSpeedPenaltyPercent', magnitude: 0.05 },
    ]);
    expect(effectsOf('artifact-fairy-robe')).toEqual([
      { type: 'MaxHealthFlat', magnitude: 1 },
      { type: 'MoveSpeedPercent', magnitude: 0.03 },
    ]);
    expect(effectsOf('artifact-scale-armor')).toEqual([
      { type: 'MaxHealthFlat', magnitude: 4 },
    ]);
    expect(effectsOf('artifact-jade-fountain-pen')).toEqual([
      { type: 'AttackDamagePercent', magnitude: 0.05 },
      { type: 'AttackSpeedPercent', magnitude: 0.05 },
      { type: 'SkillDamagePercent', magnitude: 0.1 },
    ]);
    expect(effectsOf('artifact-shining-tiara')).toEqual([
      { type: 'MaxHealthFlat', magnitude: 1 },
      { type: 'ShieldGainBonus', magnitude: 1 },
    ]);
    expect(effectsOf('artifact-priest-censer')).toEqual([
      { type: 'MaxHealthFlat', magnitude: 2 },
      { type: 'ShieldGainBonus', magnitude: 1 },
    ]);
    expect(effectsOf('artifact-blanchet-glass-bluebird')).toEqual([
      { type: 'UltimateDamagePercent', magnitude: 1 },
      { type: 'BasicAttackDamagePenaltyPercent', magnitude: 0.3 },
    ]);
  });

  it('adds the Dynamite-0 Mari dynamite as a one-stack Rare artifact', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-mari-dynamite'),
    ).toMatchObject({
      name: '마리의 다이너마이트',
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
        },
      ],
    });
  });

  it('adds the Battery-0 magitech battery as a one-stack Rare artifact', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-magitech-battery'),
    ).toMatchObject({
      name: '마도공학배터리',
      rarity: 'RARE',
      isActive: true,
      maxStacks: 1,
      effects: [{ type: 'PowerOvercharge', integerAmount: 1 }],
    });
  });

  it('adds the Reroll-0 Listy game controller as an Epic single-use spell', () => {
    expect(
      ITEM_CATALOG.find(
        (item) => item.id === 'single-spell-listy-game-controller',
      ),
    ).toMatchObject({
      name: '리스티의 게임 컨트롤러',
      rarity: 'EPIC',
      isActive: true,
      maxStacks: 1,
      effects: [{ type: 'RerollCurrentRoomRewards' }],
    });
  });

  it('adds the Magic-1 Rolet magic tool as an Epic jjangsem spell', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'jjangsem-rolet-magic-tool'),
    ).toMatchObject({
      name: '롤렛의 마술도구',
      rarity: 'EPIC',
      isActive: true,
      maxStacks: 1,
      effects: [{ type: 'ReplaceHeldArtifacts' }],
    });
  });

  it('adds the FakeMagic-0 Ellis fake magic as an Epic jjangsem spell', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'jjangsem-ellis-fake-magic'),
    ).toMatchObject({
      name: '앨리스의 가짜마법',
      rarity: 'EPIC',
      isActive: true,
      maxStacks: 1,
      effects: [{ type: 'GambleBasicStats' }],
    });
  });

  it('adds the Luck-1 clover and flower as Epic artifacts with no stack limit', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-ui-four-leaf-clover'),
    ).toMatchObject({
      name: '우이의 네잎클로버',
      rarity: 'EPIC',
      isActive: true,
      maxStacks: 0,
      effects: [{ type: 'Luck', integerAmount: 1 }],
    });
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-faded-flower'),
    ).toMatchObject({
      name: '빛바랜 꽃',
      rarity: 'EPIC',
      isActive: true,
      maxStacks: 0,
      effects: [
        { type: 'AttackDamagePercent', magnitude: 0.25 },
        { type: 'AttackSpeedPercent', magnitude: 0.15 },
        { type: 'MoveSpeedPercent', magnitude: 0.05 },
        { type: 'Luck', integerAmount: -1 },
      ],
    });
  });

  it('adds the Drone-0 enhanced drone as an Epic artifact with an Elena-exclusive strength', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-elena-enhanced-drone'),
    ).toMatchObject({
      name: '엘레나의 강화드론',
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
        {
          type: 'EnhancedDroneStrength',
          magnitude: 0.3,
          intervalSeconds: 1.5,
        },
      ],
    });
  });

  it('adds the Luck-2 happy spell as an Epic single-use spell', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'single-spell-be-happy'),
    ).toMatchObject({
      name: '행복해져라~',
      rarity: 'EPIC',
      isActive: true,
      maxStacks: 1,
      effects: [{ type: 'CurrentRoomLuckBoost', integerAmount: 1 }],
    });
  });

  it('keeps the legacy spell-final-sprint active for past Run records', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'spell-final-sprint'),
    ).toMatchObject({
      name: '막판 스퍼트',
      rarity: 'RARE',
      isActive: true,
      effects: [
        { type: 'BossRoomAttackSpeedPercent', magnitude: 0.3 },
        { type: 'BossRoomMoveSpeedPercent', magnitude: 0.05 },
      ],
    });
  });

  it('keeps the legacy spell-afterimage active for past Run records', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'spell-afterimage'),
    ).toMatchObject({
      name: '그건 내 잔상',
      rarity: 'UNCOMMON',
      isActive: true,
      maxStacks: 3,
      effects: [
        { type: 'MoveSpeedPercent', magnitude: 0.1 },
        { type: 'AttackSpeedPercent', magnitude: 0.05 },
      ],
    });
  });

  it('keeps the legacy spell-catch-that-one active for past Run records', () => {
    expect(
      ITEM_CATALOG.find((item) => item.id === 'spell-catch-that-one'),
    ).toMatchObject({
      name: '저놈 잡아라',
      rarity: 'UNCOMMON',
      isActive: true,
      effects: [{ type: 'NextCombatRoomAttackDamagePercent', magnitude: 0.1 }],
    });
  });
  it('keeps the Stack-0 effect caps and stack rules consistent', () => {
    const artifacts: readonly ItemCatalogEntry[] = (
      ITEM_CATALOG as readonly ItemCatalogEntry[]
    ).filter((item) => item.isActive && /^(item|artifact)-/.test(item.id));
    for (const item of artifacts) {
      // The effect cap is the largest effect limit when every effect stops, else 0.
      const effects = [...item.effects, ...(item.exclusiveEffects ?? [])];
      const limits = effects.map((effect) => effect.stack?.limit ?? 0);
      const cap = limits.every((limit) => limit > 0) ? Math.max(...limits) : 0;
      expect({ id: item.id, maxStacks: item.maxStacks }).toEqual({
        id: item.id,
        maxStacks: cap,
      });
    }

    expect(
      artifacts
        .filter((item) => item.maxStacks > 0)
        .map((item) => [item.id, item.maxStacks]),
    ).toEqual([
      ['item-08', 6],
      ['artifact-life-gem', 12],
      ['artifact-sist-fake-wings', 1],
      ['artifact-emergency-protection-belt', 7],
      ['artifact-aisia-wallet', 1],
      ['artifact-shasha-jar', 1],
      ['artifact-mari-dynamite', 1],
      ['artifact-magitech-battery', 1],
    ]);
    expect(
      ITEM_CATALOG.find((item) => item.id === 'artifact-clear-weather-card')
        ?.effects[0],
    ).toEqual({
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
    });
  });
});
