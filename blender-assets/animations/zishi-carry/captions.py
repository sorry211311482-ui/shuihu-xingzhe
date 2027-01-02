from PIL import Image,ImageDraw,ImageFont
import re,subprocess
font=lambda n:ImageFont.truetype('/System/Library/Fonts/Supplemental/Songti.ttc',n)
def seconds(stamp):
 h,m,s,ms=map(int,re.split('[:,]',stamp))
 return h*3600+m*60+s+ms/1000
args=['ffmpeg','-loglevel','error','-y','-framerate','24','-i','frames/%04d.jpg']
filters=['[0:v]eq=contrast=1.06:saturation=0.9:gamma=1.06,format=yuv420p[v0]']
for i,line in enumerate(open('cues.srt').read().strip().split('\n\n'),1):
 _,span,txt=line.splitlines()
 a,b=map(seconds,span.split(' --> '))
 im=Image.new('RGBA',(1440,100))
 d=ImageDraw.Draw(im)
 who,words=txt.split('：')
 x=(1440-d.textlength(words,font=font(36))-110)/2
 d.text((x,48),who,font=font(26),anchor='lm',fill='#ffda96',stroke_width=2,stroke_fill='#1d120ccc')
 d.text((x+105,48),words,font=font(36),anchor='lm',fill='#fffaf0',stroke_width=2,stroke_fill='#1d120ccc')
 im.save(f'title{i}.png')
 args+=['-i',f'title{i}.png']
 filters.append(f"[v{i-1}][{i}:v]overlay=0:484:enable='between(t,{a},{b})'[v{i}]")
filters.append(f'[v{i}]fade=in:d=0.5,fade=out:st=19.5:d=0.5[out]')
subprocess.run(args+['-filter_complex',';'.join(filters),'-map','[out]','-c:v','libx264','-crf','16','-pix_fmt','yuv420p','-movflags','faststart','Carry.mp4'],check=True)
