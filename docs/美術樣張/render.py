from PIL import Image as I, ImageDraw as D, ImageFont as F, ImageFilter as IF, ImageChops as IC
from pathlib import Path
import math as M,random as R,sys
OUT=Path(__file__).parent
FONT='/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc'
BOLD='/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc'
SERIF='/usr/share/fonts/opentype/noto/NotoSerifCJK-Regular.ttc'
sty={
'A':dict(base='#e4d8ba',pane='#f1e7cc',ink='#2c3334',sub='#525b52',red='#a04940',rim='#b2a286',sea='#588286',light='#849796',sky='#e9d8b1',hill=['#abae8f','#939879','#687c71','#536d61'],tile='#825e52',wall='#e3d4ac',floor='#bfae83',sail='#f4e7c5'),
'B':dict(base='#e8dec7',pane='#fff2d5',ink='#203f41',sub='#496164',red='#9b4634',rim='#bca785',sea='#6eaaa2',light='#9cc5b2',sky='#f0dcb3',hill=['#b4bba1','#93afa0','#699589','#497b78'],tile='#a35642',wall='#e8cb91',floor='#ccaa76',sail='#fff0c6'),
'C':dict(base='#26383e',pane='#34454a',ink='#f4e4bc',sub='#c8c4a6',red='#a98d54',rim='#73817a',sea='#537c80',light='#88a5a0',sky='#c0ac91',hill=['#a0aa94','#889d90','#65827a','#4c6f68'],tile='#945d56',wall='#c7b28a',floor='#a79477',sail='#e0c99d')}
def rgb(c): return tuple(int(c.lstrip('#')[i:i+2],16) for i in [0,2,4]) if isinstance(c,str) else c
def mix(a,b,k):
 a,b=rgb(a),rgb(b)
 return tuple(int(x*(1-k)+y*k) for x,y in zip(a,b))
def line(d,q,c,w=1): d.line(q,fill=c,width=w,joint='curve')
def ship(d,x,y,w,h,n,p):
 # origin is the hull center at waterline
 cv=lambda Q:[(round(x+a*w),round(y+b*h)) for a,b in Q]
 def poly(q,c,o=None): d.polygon(cv(q),fill=c,outline=o)
 def ln(q,c,k=1): line(d,cv(q),c,k)
 hull='#383b39' if n==0 else '#4f4240' if n==1 else '#39434a'
 poly([(-.47,-.12),(-.36,.18),(-.22,.23),(.35,.18),(.49,-.15),(.28,-.09),(-.27,-.09)],hull)
 ln([(-.43,-.05),(-.16,.03),(.19,.01),(.42,-.07)],p['rim'],2)
 for k in range(3):
  ln([(-.27,.039+k*.046),(.16,.05+k*.045),(.30,.012+k*.046)],mix(hull,p['floor'],.37),1)
 masts=[(-.02,-.91)] if n==0 else [(-.21,-.77),(.15,-1.04)] if n==1 else [(-.26,-.83),(.00,-1.21),(.25,-1.00)]
 for j,(m,z) in enumerate(masts):
  ln([(m,.04),(m,z-.07)],hull,2)
  ln([(m,z-.06),(m+.105,z-.01),(m,z+.055)],p['red'],2)
  if n<2:
   poly([(m+.01,z+.02),(m+.19,z+.19),(m+.22,z+.41),(m+.20,z+.61),(m+.09,z+.7),(m+.01,z+.64)] if n==1 else [(m,z+.04),(m+.29,-.21),(m,-.20)],p['sail'],hull)
   if n:
    for i in range(4): ln([(m+.01,z+.14+i*.145),(m+.20,z+.20+i*.125)],mix(hull,p['sail'],.35),1)
  else:
   for i in range(2):
    t=z+.1+i*.30
    poly([(m-.105,t),(m+.125,t+.034),(m+.112,t+.23),(m-.087,t+.205)],p['sail'],hull)
    ln([(m-.11,t),(m+.14,t+.037)],hull,1)
   ln([(m,z),(m-.14,-.10)],mix(hull,p['rim'],.3))
def landscape(st,p):
 w,h=864,418; rnd=R.Random(1628); out=I.new('RGB',(w,h)); d=D.Draw(out,'RGB'); mood=st
 for y in range(h):
  if y<194: c=mix(p['sky'],p['pane'],.66*(1-y/194))
  else: c=mix(p['light'],p['sea'],min(1,(y-194)/217+.1))
  d.line((0,y,w,y),fill=c)
 # autumn sun and mist line
 d.ellipse((650,27,707,84),fill=mix(p['sky'],'#fbefc5',.81))
 for j,col in enumerate(p['hill']):
  rr=R.Random(81+j); q=[]
  for x in range(-16,w+24,9):
   yy=135+j*13-((21+j*7)*M.sin(x/(74+j*11)+j*.86)**2+(14+j*3)*M.sin(x/(27+j*8)+.7*j)**2)
   q.append((x,round(yy+rr.uniform(-3,3))))
  d.polygon(q+[(w,193+j*6),(0,195+j*6)],fill=col)
  if mood=='A':
   line(d,q,mix(col,p['ink'],.22))
   for x,y in q[::2]:
    line(d,[(x,y+5),(x-10,y+33)],mix(col,p['ink'],.23))
 for i in range(440):
  y=rnd.randrange(195,418); x=rnd.randrange(-25,w); ll=rnd.randrange(4,63)
  cc=mix(p['light'],p['sea'],rnd.uniform(.35,.83))
  line(d,[(x,y),(x+ll,y)],cc,1 if mood!='C' else 2)
 # riverside village bank and stone causeway curving right
 Q=[(0,158),(102,174),(150,182),(213,216),(258,233),(334,233),(350,245),(338,257),(264,261),(227,277),(193,314),(135,358),(149,418),(0,418)]
 d.polygon(Q,fill=p['floor'])
 line(d,Q[:-1],mix(p['ink'],p['floor'],.36),7)
 line(d,[(0,329),(135,312),(215,271),(266,255),(337,250)],mix(p['wall'],p['floor'],.34),7)
 for i in range(130):
  x=rnd.randrange(0,270); y=rnd.randrange(218,418)
  if x<190-(y-260)*.30:
   cc=mix(p['floor'],p['ink'],rnd.uniform(.09,.34))
   line(d,[(x,y),(x+11,y-2)],cc)
 def house(x,y,b,h):
  wall=p['wall'];roof=p['tile']
  d.polygon([(x,y),(x+b,y+2),(x+b,y+h),(x,y+h+9)],fill=wall,outline=p['ink'])
  d.polygon([(x+b,y+2),(x+b+18,y-7),(x+b+18,y+h-13),(x+b,y+h)],fill=mix(wall,p['ink'],.24))
  d.polygon([(x-10,y+4),(x+b/2,y-h*.65),(x+b+26,y-8),(x+b+10,y+4),(x-10,y+9)],fill=roof,outline=mix(p['ink'],roof,.27))
  line(d,[(x-9,y+4),(x+b/2,y-h*.65),(x+b+27,y-8)],mix(roof,p['wall'],.42),2)
  for i in range(4):
   u=x+8+i*(b-8)/4
   d.rectangle((u,y+h*.45,u+6,y+h*.79),fill=p['ink'])
   if mood=='A': line(d,[(u-5,y+5),(u+8,y-13)],mix(roof,p['ink'],.43))
  line(d,[(x+2,y+h),(x+b-1,y+h-3)],mix(wall,p['ink'],.42))
 for q in [(8,137,34,24),(41,151,44,23),(88,165,41,25),(122,179,42,29),(159,196,40,25),(203,214,38,25),(245,226,34,17),(4,198,77,49),(54,233,54,39),(6,293,68,45),(-4,360,76,53)]:
  house(*q)
 # Three-tier beacon
 bx,by=98,196
 for i in range(3):
  y=by-i*29; ww=62-i*13
  d.rectangle((bx-ww*.34,y-24,bx+ww*.34,y+10),fill=mix(p['wall'],p['red'],.31),outline=p['ink'],width=2)
  for j in (-1,0,1):
   xx=bx+j*ww*.21; d.rectangle((xx-4,y-15,xx+4,y+2),fill=p['ink'])
  d.polygon([(bx-ww*.65,y-24),(bx-ww*.40,y-28),(bx,y-39),(bx+ww*.40,y-28),(bx+ww*.65,y-24),(bx+ww*.54,y-19),(bx-ww*.54,y-19)],fill=p['tile'],outline=p['ink'])
  line(d,[(bx-ww*.61,y-24),(bx,y-36),(bx+ww*.61,y-24)],mix(p['tile'],p['wall'],.50),2)
 line(d,[(bx,95),(bx,111)],p['ink'],3)
 # cranes, quay goods and workers
 for xx,yy in [(151,289),(179,272),(296,244)]:
  line(d,[(xx,yy),(xx,yy-39),(xx+22,yy-49),(xx+26,yy-22)],p['ink'],2)
  line(d,[(xx,yy-34),(xx+19,yy-46)],p['ink'],2)
 for j in range(13):
  x=88+(j*23)%206; y=int(321-(x-88)*.33+(j%4-2)*13)
  d.ellipse((x-3,y-10,x+3,y-4),fill=mix(p['wall'],p['tile'],.29))
  line(d,[(x,y-3),(x-2,y+8)],p['red'] if j%3==0 else p['ink'],3)
  line(d,[(x-2,y+7),(x-4,y+13)],p['ink'])
  if j%2==0:d.rectangle((x+5,y+1,x+13,y+9),fill=mix(p['floor'],p['ink'],.32))
 for v in [(269,295,92,61,0),(413,283,129,90,1),(666,324,239,178,1),(759,218,72,53,0),(469,375,108,74,0)]:
  xx,yy,ww,hh,n=v
  for k in range(11):
   yy2=yy+14+k*2
   line(d,[(xx-ww*.40+(k%3)*13,yy2),(xx+ww*.42-(k%4)*11,yy2)],mix(p['sea'],p['light'],.35+(k%3)*.14))
  ship(d,*v,p)
 for x,y in [(549,83),(566,72),(583,88),(397,104),(411,92),(424,99)]:
  line(d,[(x-5,y-1),(x-2,y-3),(x,y),(x+2,y-3),(x+5,y-1)],mix(p['ink'],p['sky'],.22))
 if st=='A':
  d=D.Draw(out)
  for y in range(207,418,4):
   x=rnd.randrange(303,622)
   line(d,[(x,y),(x+rnd.randint(30,180),y-1)],mix(p['sea'],p['ink'],.14))
  out=grain(out,22,21)
 if st=='B':
  glaze=I.new('RGBA',out.size); gd=D.Draw(glaze)
  for j in range(210):
   x=rnd.randrange(w); y=rnd.randrange(h)
   c=out.getpixel((x,y))
   s=rnd.randrange(7,37)
   gd.ellipse((x-s,y-s*.4,x+s,y+s*.4),fill=(*mix(c,p['sky'],rnd.random()*.26),rnd.randint(8,43)))
  out=I.alpha_composite(out.convert('RGBA'),glaze.filter(IF.GaussianBlur(3))).convert('RGB')
  out=I.blend(out,out.filter(IF.GaussianBlur(1.2)),.50)
  out=grain(out,12,22)
 if st=='C': out=out.resize((216,104),I.Resampling.NEAREST).quantize(colors=20,method=I.Quantize.MEDIANCUT).convert('RGB').resize((w,h),I.Resampling.NEAREST)
 return out
def grain(im,n,seed):
 r=R.Random(seed); w,h=im.size
 g=I.frombytes('L',(w,h),bytes(max(0,min(255,128+r.randrange(-n,n+1))) for i in range(w*h)))
 return I.blend(im,I.merge('RGB',(g,g,g)),.12)
def portrait(which,st,p):
 im=I.new('RGB',(96,94),p['sea']); d=D.Draw(im)
 ink=p['ink']; skin='#cf9a68' if which==0 else '#ddb183'
 if st=='C': ink='#27383d'
 # distinct scarf vs broad straw hat
 d.ellipse((2,2,94,96),fill=mix(p['light'],p['sky'],.35))
 d.polygon([(5,94),(10,74),(36,66),(56,67),(86,76),(93,94)],fill='#6b474a' if which==0 else '#42596a',outline=ink)
 d.polygon([(41,58),(53,59),(61,74),(49,84),(36,69)],fill=skin,outline=ink)
 d.ellipse((27,17,67,69),fill=skin,outline=ink,width=2)
 d.polygon([(28,39),(32,25),(41,22),(60,24),(67,40),(65,50),(66,59),(62,62),(58,68),(44,71),(36,64),(31,51)],fill=skin,outline=ink)
 d.polygon([(55,38),(56,55),(61,58),(54,59),(49,66),(43,66),(48,53)],fill=mix(skin,'#794c43',.24))
 if which==0:
  d.polygon([(24,39),(25,21),(33,11),(48,8),(65,15),(70,27),(66,42),(62,31),(40,28),(34,40),(33,52),(27,49)],fill='#884e4b',outline=ink)
  d.polygon([(26,34),(28,22),(52,13),(59,16),(36,25),(35,35)],fill='#b56b59')
  d.polygon([(27,48),(20,56),(18,79),(29,74),(35,50)],fill='#884e4b',outline=ink)
  d.ellipse((31,50,35,55),fill='#f6cd70')
 else:
  d.polygon([(29,34),(37,24),(64,30),(67,47),(62,54),(60,37),(40,36),(37,48),(29,45)],fill='#323b3b',outline=ink)
  d.polygon([(8,34),(22,25),(32,23),(47,9),(61,17),(67,26),(91,31),(79,40),(43,41),(19,39)],fill='#bf9b62',outline=ink)
  for x in range(24,72,7):line(d,[(x,35),(46,13)],'#e0c180')
 line(d,[(40,44),(44,42),(47,43)],ink,2);line(d,[(55,43),(58,42),(61,43)],ink,2)
 line(d,[(45,58),(50,58),(54,57)],mix(skin,ink,.57),2)
 line(d,[(13,91),(28,78),(47,94),(58,83),(70,89)],'#c6a47d',2)
 if st=='A':
  for i in range(8):line(d,[(7+i*3,91),(20+i*3,78)],mix(ink,p['red'],.35),1)
  im=grain(im,18,51)
 if st=='B': im=I.blend(im,im.filter(IF.GaussianBlur(1.0)),.44)
 if st=='C': im=im.resize((32,31),I.Resampling.NEAREST).quantize(13).convert('RGB').resize((96,94),I.Resampling.NEAREST)
 return im
def scene(st):
 p=sty[st]; im=I.new('RGB',(1280,720),p['base']); d=D.Draw(im)
 if st=='A': im=grain(im,25,1628);d=D.Draw(im)
 def rect(b,fill=None,o=None,r=0,w=1):
  if r:d.rounded_rectangle(b,radius=r,fill=fill,outline=o,width=w)
  else:d.rectangle(b,fill=fill,outline=o,width=w)
 def txt(x,y,s,size=18,c=None,heavy=False,a=None):
  f=F.truetype(BOLD if heavy else SERIF if st=='A' else FONT,size,index=3)
  d.text((x,y),s,font=f,fill=c or p['ink'],anchor=a,stroke_width=0)
 def small(x,y,s):txt(x,y,s,14,p['sub'])
 rect((23,19,1261,78),p['pane'],p['rim'],5 if st=='B' else 0)
 txt(43,25,'信局首航',29,heavy=True)
 line(d,[(178,33),(178,65)],p['rim'])
 txt(195,36,'月港航海簿',18)
 txt(746,38,'福建海澄　·　1628 年',16,p['sub'])
 txt(1239,38,'現金  2,480  ｜  補給  22 日',16,a='ra')
 rect((23,94,890,517),p['pane'],p['rim'],3)
 im.paste(landscape(st,p),(25,96))
 rect((42,110,233,204),p['pane'],p['rim'],3)
 txt(54,112,'月港',32,heavy=True)
 small(56,159,'福建海澄　｜　石碼頭')
 rect((42,211,135,237),p['red'])
 txt(48,212,'港口視圖',14,'#f7ebce')
 if st=='A':
  rr=R.Random(99)
  for j in range(110):
   x,y=rr.randrange(44,134),rr.randrange(212,236)
   if x>108 or y>230 or y<215: d.point((x,y),p['pane'])
 rect((42,470,286,497),p['pane'],p['rim'])
 small(52,470,'海潮向東　｜　岸邊貨船可見')
 # transaction panel
 rect((908,94,1261,517),p['pane'],p['rim'],5 if st=='B' else 0)
 txt(925,107,'交易所',24,heavy=True);small(1203,116,'第 18 日')
 line(d,[(922,148),(1246,148)],p['rim'])
 for x,s in [(934,'貨品'),(1110,'每件'),(1200,'庫存')]:small(x,156,s)
 for i,(s,v,n) in enumerate([('生絲','48','16'),('瓷器','32','21'),('茶葉','16','34')]):
  y=181+i*48
  if i==0:rect((922,y,1246,y+43),mix(p['pane'],p['red'],.17),p['rim'],2);rect((922,y,925,y+43),p['red'])
  else:line(d,[(926,y+43),(1240,y+43)],p['rim'])
  txt(935,y+6,s,19,heavy=i==0);txt(1114,y+6,v,19);txt(1209,y+7,n,17,p['sub'])
 rect((924,332,1035,369),p['pane'],p['rim'],4 if st=='B' else 0)
 txt(934,338,'−　1　＋',18)
 rect((1128,332,1245,369),p['red'],p['rim'],4 if st=='B' else 0)
 txt(1186,339,'買入',18,'#fff2d3',heavy=True,a='ma')
 # minimap
 rect((922,384,1246,502),p['sea'],p['rim'],3)
 d.polygon([(923,386),(1049,386),(1023,399),(1007,411),(981,411),(966,432),(935,448),(923,451)],fill=p['floor'],outline=p['rim'])
 d.polygon([(1102,412),(1113,424),(1113,444),(1094,466),(1087,451),(1091,426)],fill=p['floor'],outline=p['rim'])
 d.polygon([(1151,475),(1166,459),(1191,462),(1227,499),(1144,499)],fill=p['floor'],outline=p['rim'])
 for j in range(11):
  a=j/11; x=round(997+98*a); y=round(416+34*a)
  d.rectangle((x,y,x+3,y+2),fill='#f8dd9f')
 for x,y in [(999,417),(1098,455)]:
  d.ellipse((x-4,y-4,x+4,y+4),fill='#de986a',outline='#f0d4a2')
 rect((928,390,980,414),p['pane'],p['rim'],2);txt(934,390,'海圖',14,p['ink'])
 txt(1237,393,'北',13,'#fff2d3',a='ra')
 # two portraits plus fleet on distinct title bar
 rect((23,532,520,678),p['pane'],p['rim'],4 if st=='B' else 0)
 rect((535,532,1261,678),p['pane'],p['rim'],4 if st=='B' else 0)
 for j,(name,role) in enumerate([('林月娘','行商'),('陳汀生','領航')]):
  x=38+j*241
  im.paste(portrait(j,st,p),(x,553))
  txt(x+109,560,name,20,heavy=True)
  small(x+111,594,role)
  small(x+111,627,'本地貨價' if j==0 else '沿岸航路')
 line(d,[(270,553),(270,653)],p['rim'])
 txt(548,537,'船隊',21,heavy=True);small(621,543,'三艘船型　｜　沿海至遠洋')
 for j,name in enumerate(['沿岸小艇','雙桅商船','三桅海舶']):
  x=550+231*j
  rect((x,574,x+217,662),mix(p['pane'],p['sea'],.12),p['rim'],2)
  tile=I.new('RGB',(209,61),mix(p['pane'],p['sea'],.12))
  td=D.Draw(tile)
  line(td,[(26,49),(181,49)],p['light'])
  ship(td,103,45,104,33,j,p)
  if st=='C':tile=tile.resize((70,20),I.Resampling.NEAREST).quantize(10).convert('RGB').resize((209,61),I.Resampling.NEAREST)
  if st=='B':tile=I.blend(tile,tile.filter(IF.GaussianBlur(.7)),.30)
  im.paste(tile,(x+4,576))
  txt(x+108,637,name,14,a='ma')
 txt(26,688,'滑鼠點選　｜　方向鍵切換　｜　Enter 確認',13,p['sub'])
 txt(1257,688,'美術樣張　'+st,13,p['sub'],a='ra')
 im.save(OUT/f'月港_{st}.jpg',quality=91,optimize=True,subsampling=0)
for st in sty:scene(st)
