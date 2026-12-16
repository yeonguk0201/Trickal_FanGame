"""Editable drafts only. Tile coordinates use the Basic floor inside each 16 x 9 cell."""
SHAPES = {
    'ell-giyeok': ('ㄱ', (0, 1, 3)),
    'ell-nieun': ('ㄴ', (0, 2, 3)),
    'ell-giyeok-flip': ('반전 ㄱ', (1, 0, 2)),
    'ell-nieun-flip': ('반전 ㄴ', (1, 3, 2)),
}

# Each motif describes horizontal runs (column, row, symbols) in a 13 x 7 floor.
MOTIFS = {
    'quarry': [(1,0,'##G'),(9,5,'###'),(10,6,'R#'),(3,4,'##')],
    'vein': [(2,1,'G##'),(8,5,'##G'),(5,3,'#R#')],
    'gate': [(3,0,'T'),(3,1,'T'),(3,2,'#'),(9,4,'#'),(9,5,'T'),(9,6,'T')],
    'grove': [(0,0,'TTT'),(8,0,'T'),(3,4,'T'),(9,2,'T'),(10,6,'TTT')],
    'isles': [(2,1,'ooo'),(3,2,'o'),(8,5,'ooo'),(9,4,'o')],
    'banks': [(0,0,'oooo'),(0,1,'oo'),(9,6,'oooo'),(11,5,'oo')],
    'bridge': [(4,2,'ooooo'),(4,4,'ooooo')],
    'web': [(2,0,'www'),(3,1,'Pw'),(4,2,'w'),(8,4,'w'),(8,5,'wP'),(8,6,'www')],
    'nest': [(4,2,'ww'),(7,4,'ww'),(6,3,'H'),(0,6,'T'),(12,0,'T')],
    'fire': [(0,0,'****'),(2,1,'**'),(4,2,'*'),(8,4,'*'),(9,5,'**'),(9,6,'****')],
    'kiln': [(3,2,'#*#'),(7,4,'#*#'),(1,6,'M'),(11,0,'M')],
    'clock': [(3,2,'aaa'),(7,2,'bbb'),(3,4,'bbb'),(7,4,'aaa')],
    'steps': [(2,0,'aa'),(4,2,'bb'),(7,4,'aa'),(9,6,'bb')],
    'fungi': [(2,0,'~P~'),(8,6,'~P~'),(4,3,'P'),(8,3,'P')],
    'mud': [(3,1,'mm'),(4,2,'mm'),(7,4,'mm'),(8,5,'mm')],
    'pantry': [(0,0,'TB#'),(10,6,'#ST'),(4,3,'#'),(8,3,'#')],
    'cache': [(5,2,'###'),(5,3,'#g.'),(5,4,'###')],
    'thorns': [(2,1,'#Z#'),(8,5,'#Z#'),(5,3,'^.^')],
    'powder': [(2,5,'#X#'),(8,1,'#X#'),(6,3,'M')],
}
# First arm, elbow, second arm. The seams stay open for turning and dodging.
DRAFTS = [
    (0,'gold-trail','황금 광맥','quarry vein gate'),
    (1,'silk-road','거미줄 숲길','web grove nest'),
    (2,'canal','끊어진 운하','banks bridge isles'),
    (3,'ember','불씨 계단','fire kiln gate'),
    (0,'pendulum','시계추 회랑','steps clock steps'),
    (1,'spore','포자 늪지','fungi isles mud'),
    (2,'larder','숨은 식료품점','pantry cache grove'),
    (3,'bramble','가시 울타리','gate thorns grove'),
    (0,'mine','폭약 채석장','powder quarry powder'),
    (1,'honey','벌집 과수원','grove nest pantry'),
    (2,'tide','밀물과 썰물','bridge steps banks'),
    (3,'bog','늪지 징검돌','mud banks fungi'),
    (0,'vault','금고로 가는 다리','isles cache bridge'),
    (1,'furnace','용광로 골목','kiln clock fire'),
    (2,'burrow','버섯 굴','nest fungi web'),
]


def build():
    masks, doors, rooms = {}, {}, []
    for profile, (_, cells) in SHAPES.items():
        mask = [['.'] * 29 for _ in range(16)]
        missing = next(i for i in range(4) if i not in cells)
        for r in range(16):
            for c in range(29):
                if (c >= 13 if missing % 2 else c < 16) and (r >= 7 if missing // 2 else r < 9):
                    mask[r][c] = '-'
        doors[profile] = []
        for i in cells:
            x, y = i % 2, i // 2
            for dx, dy in ((0,-1),(0,1),(-1,0),(1,0)):
                if any((j%2,j//2)==(x+dx,y+dy) for j in cells):
                    continue
                r, c = 9*y+3+3*dy, 16*x+6+6*dx
                doors[profile].append([r,c])
                # Room-0 (docs/31 §4.5): the door passage X is one cell deep; the chest/spawn clearance O two.
                for depth in range(2):
                    for side in range(-2,3):
                        mask[r-depth*dy+side*dx][c-depth*dx+side*dy] = 'O' if abs(side)==2 or depth else 'X'
        masks[profile] = [''.join(row) for row in mask]
    for shape, slug, title, motifs in DRAFTS:
        profile = list(SHAPES)[shape]
        label, cells = SHAPES[profile]
        grid = [['.'] * 29 for _ in range(16)]
        for arm, (cell, motif) in enumerate(zip(cells, motifs.split(), strict=True)):
            x, y = 16*(cell%2), 9*(cell//2)
            for c,r,run in MOTIFS[motif]:
                grid[y+r][x+c:x+c+len(run)] = run
            for c,r,n in [(3,3,arm+1),(9,3,arm+4),(6,2 if arm!=1 else 4,arm+7)]:
                if grid[y+r][x+c]!='.':
                    c,r = (2,3) if motif == 'cache' else (6,3)
                assert grid[y+r][x+c]=='.', title
                grid[y+r][x+c]=str(n)
        rooms.append(dict(id=profile+'-'+slug,profile=profile,title=label+' · '+title,
                          note='편집용 시안 · 게임 미적용',source='시안',weight=100,difficulty=1,
                          grid=[''.join(row) for row in grid],roles={},spikes={},waves=[],exclude=[],
                          floors='',autoSpawns=False,noEnemies=False,noClearChest=False))
    return dict(rooms=rooms,masks=masks,doors=doors,labels={p:v[0] for p,v in SHAPES.items()})
