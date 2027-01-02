from PIL import Image,ImageDraw,ImageFont
import subprocess
f=ImageFont.truetype('/System/Library/Fonts/Supplemental/Songti.ttc',28)
g=ImageFont.truetype('/System/Library/Fonts/Supplemental/Songti.ttc',20)
p=subprocess.Popen(['ffmpeg','-v','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s','1280x720','-r','30','-i','-','-c:v','libx264','-crf','16','-pix_fmt','yuv420p','-movflags','faststart','Road.mp4'],stdin=subprocess.PIPE)
lines=open('pose.csv').read().splitlines()[1:]
assert len(lines)==540
for i in range(270):
 im=Image.open(f'frames/{i:04}.jpg').convert('RGB')
 d=ImageDraw.Draw(im,'RGBA')
 t=i*2
 label,tip=next((x,y) for end,x,y in [(110,'徒手三连击','J   J   J'),(189,'侧闪','空格'),(265,'格挡','按住 K'),(350,'受击','未防守'),(427,'格挡反击','来拳前按 K'),(540,'徒手三连击','J   J   J')] if t<end)
 d.rectangle((26,22,310,105),fill=(21,19,16,210))
 d.rectangle((26,22,31,105),fill='#e0a65b')
 d.text((48,30),label,font=f,fill='#fff3db')
 d.text((49,71),tip,font=g,fill='#edbc78')
 d.text((1240,30),'校场练习    /    命中  '+lines[t].split(',')[3],font=g,fill='white',anchor='ra',stroke_width=2,stroke_fill='#24201a')
 p.stdin.write(im.tobytes())
p.stdin.close()
assert p.wait()==0
