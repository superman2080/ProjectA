"""face_shapes.py 미리보기를 한 장으로 붙인다: python sheet.py <폴더> <이름> <상태 이름들(|로 구분)>"""
import sys
from PIL import Image, ImageDraw

folder, name, states = sys.argv[1], sys.argv[2], sys.argv[3].split('|')
W, PER = 300, 6
rows = -(-len(states) // PER)
sheet = Image.new('RGB', (W * PER, rows * (W * 3 + 20)), 'white')
for i, s in enumerate(states):
    x, y = i % PER * W, i // PER * (W * 3 + 20)
    ImageDraw.Draw(sheet).text((x + 6, y + 4), s, fill='black')
    for v in range(3):
        sheet.paste(Image.open(f'{folder}/{name}_{i:02d}_{v}.png').convert('RGB').resize((W, W)), (x, y + 20 + v * W))
sheet.save(f'{folder}/{name}_sheet.png')
