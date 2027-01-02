from PIL import Image,ImageFont,ImageDraw
import csv,subprocess
font=lambda n:ImageFont.truetype('/System/Library/Fonts/Supplemental/Songti.ttc',n)
title,info=font(33),font(21)
proc=subprocess.Popen(['ffmpeg','-v','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s','1280x720','-r','30','-i','-','-c:v','libx264','-crf','17','-pix_fmt','yuv420p','-movflags','faststart','WuSong-Arms.mp4'],stdin=subprocess.PIPE)
def output(im):proc.stdin.write(im.convert('RGB').tobytes())
labels=['踏步斜劈','反手横斩','蓄力下劈','架刀反击','转腰横扫','回身拦击','换握前刺','架棍反击']
start=0
for i,c in enumerate(csv.DictReader(open('timing.csv'))):
 n=int(c['last'])+1
 for j in range(n):
  im=Image.open(f'poses/{start+j:04d}.jpg')
  draw=ImageDraw.Draw(im,'RGBA')
  draw.rectangle((32,34,351,134),(22,21,17,220))
  draw.rectangle((32,34,36,134),'#c06c3f')
  draw.text((54,44),('刀' if i<4 else '棍')+'  /  '+labels[i],font=title,fill='#fff5db')
  draw.text((55,96),f"半速    接触 {c['hitFirst']}–{c['hitLast']} 帧    取消 {c['cancel']} 帧",font=info,fill='#f1c895')
  draw.rectangle((32,137,351,141),'#5a4934')
  draw.rectangle((32,137,32+319*j/(n-1),141),'#edb85e' if not int(c['hitFirst'])<=j<=int(c['hitLast']) else '#ffffff')
  output(im)
 start+=n
for path,first,count in [('staff',125,144),('staff',875,132)]:
 for j in range(count):
  im=Image.open(f'{path}/frame{first+int(j*24/30)}.jpg')
  draw=ImageDraw.Draw(im,'RGBA');draw.rectangle((33,88,352,132),(20,18,16,215))
  draw.text((50,96),'Unity Play   /   原速 · 模拟输入',font=info,fill='#ffdfad')
  output(im)
proc.stdin.close();assert proc.wait()==0
