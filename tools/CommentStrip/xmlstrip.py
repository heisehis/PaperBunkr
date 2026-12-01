import re,sys,xml.etree.ElementTree as ET
def canon(t):
    root=ET.fromstring(t.encode('utf-8'))
    out=[]
    def walk(e):
        out.append((e.tag,tuple(sorted(e.attrib.items())),(e.text or '').strip()))
        for c in e: walk(c); out.append(('tail',(c.tail or '').strip()))
    walk(root); return out
changed=fail=0
for path in open(sys.argv[1],encoding='utf-8').read().split():
    raw=open(path,'rb').read(); bom=raw.startswith(b'\xef\xbb\xbf')
    t=raw[3 if bom else 0:].decode('utf-8')
    lines=t.splitlines(keepends=True)
    starts=[];pos=0
    for l in lines: starts.append(pos); pos+=len(l)
    def lineof(p):
        import bisect; return bisect.bisect_right(starts,p)-1
    deleted=[False]*len(lines); edits={}
    for m in re.finditer(r'<!--[\s\S]*?-->',t):
        if 'motion: reflow' in m.group(0): continue
        s,e=m.start(),m.end(); l1,l2=lineof(s),lineof(e-1)
        pre=t[starts[l1]:s]; body2=lines[l2].rstrip('\r\n'); suf=t[e:starts[l2]+len(body2)]
        if not pre.strip() and not suf.strip():
            for i in range(l1,l2+1): deleted[i]=True
        elif l1==l2:
            ls=starts[l1]; a=s-ls; b=e-ls
            if not suf.strip(): 
                while a>0 and lines[l1][a-1] in ' \t': a-=1
                b=len(body2)
            elif not pre.strip():
                while b<len(body2) and lines[l1][b] in ' \t': b+=1
            edits.setdefault(l1,[]).append((a,b))
        else:
            print('MULTILINE INLINE',path,l1+1); fail+=1
    def eff(i):
        x=lines[i]; body=x.rstrip('\r\n'); nl=x[len(body):]
        for a,b in sorted(edits.get(i,[]),reverse=True): body=body[:a]+body[b:]
        return body,nl
    blank=lambda i: not eff(i)[0].strip()
    for _ in range(4):
        ch=False; i=0; n=len(lines)
        while i<n:
            if not deleted[i] or (i>0 and deleted[i-1]): i+=1; continue
            j=i
            while j<n and deleted[j]: j+=1
            p,q=i-1,j
            if p>=0 and q<n and blank(p) and blank(q): deleted[q]=True; ch=True
            i=j
        if not ch: break
    new=''.join(''.join(eff(i)) for i in range(len(lines)) if not deleted[i])
    if new==t: continue
    try:
        if canon(new)!=canon(t): print('NOT EQUIVALENT',path); fail+=1; continue
    except Exception as ex: print('PARSE',path,ex); fail+=1; continue
    changed+=1
    if '--dry' not in sys.argv: open(path,'wb').write((b'\xef\xbb\xbf' if bom else b'')+new.encode('utf-8'))
print('changed',changed,'fail',fail)
