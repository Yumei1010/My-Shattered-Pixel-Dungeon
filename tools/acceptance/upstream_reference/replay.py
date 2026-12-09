"""Independent input-driven JVM adapter for the frozen R-001 fixture protocol.

This module does not import tools/reference or implement RNG, BFS, or shadowcasting.
Call it through verify.py so source pinning and protocol validation run first.
"""
from pathlib import Path
import json
import subprocess

def replay(fixture: Path, jdk: Path, root: Path, sources: list[Path]) -> dict:
    statements=[]
    expected=[]
    omitted=[]
    def literal(x): return json.dumps(str(x))
    def output(label, expression, value):
        statements.append('System.out.println('+literal(label+'|')+' + ('+expression+'));')
        expected.append(label+'|'+(str(value).lower() if isinstance(value,bool) else str(value)))

    rngpath=fixture/'rng/cases.json'
    if rngpath.exists():
        doc=json.loads(rngpath.read_text(encoding='utf8'))
        for case in doc['cases']:
            i,e,cid=case['input'],case['expected'],case['caseId']
            if 'programs' in i:
                results={row['callId']:row for row in e['results']}
                assert len(results)==len(e['results']), cid+': duplicate callId'
                for program,calls in i['programs'].items():
                    statements.append('Random.resetGenerators(); com.watabou.noosa.Game.reported.clear();')
                    for call in calls:
                        row=results[call['callId']]
                        signature=call['api'].removeprefix('com.watabou.utils.Random.')
                        method,types=signature.split('(',1)
                        types=types[:-1].split(',') if types[:-1] else []
                        assert method in {'Int','Long','Float','IntRange','NormalFloat','NormalIntRange','pushGenerator','popGenerator','resetGenerators'},signature
                        args=[]
                        for typ,arg in zip(types,call['args'],strict=True):
                            if typ=='long': args.append('Long.parseLong('+literal(arg['dec'])+')')
                            elif typ=='float': args.append('Float.intBitsToFloat((int)Long.parseLong('+literal(arg['bitsHex32'])+',16))')
                            elif typ=='boolean': args.append(str(arg).lower())
                            elif typ=='int': args.append(str(int(arg)))
                            else: raise ValueError(typ)
                        expr='Random.'+method+'('+','.join(args)+')'
                        label=cid+':'+program+':'+call['callId']
                        if row.get('returns')=='void':
                            statements.append(expr+';');output(label,'"void"','void')
                        else:
                            value=row['value']
                            if isinstance(value,dict) and value.get('nondeterministic'):
                                java_type={'Float':'float','Long':'long','Int':'int'}[method]
                                statements.append('{ '+java_type+' observed='+expr+';')
                                output(label,'"unfrozen"','unfrozen')
                                if 'inUnitInterval' in value:
                                    output(label+':inUnitInterval','observed>=0f && observed<1f',value['inUnitInterval'])
                                if 'withinBounds' in value:
                                    lower='0'
                                    upper=args[0] if types and types[0] in ('int','float') else '1'
                                    if types in (['int','int'],['float','float']):
                                        lower,upper=args
                                    output(label+':withinBounds','observed>='+lower+' && observed<'+upper,value['withinBounds'])
                                statements.append('}')
                            elif isinstance(value,dict) and 'dec' in value:
                                output(label,expr,value['dec'])
                            elif isinstance(value,dict) and 'bitsHex32' in value:
                                output(label,'String.format(java.util.Locale.ROOT,"%08X",Float.floatToRawIntBits('+expr+'))',value['bitsHex32'])
                            else: output(label,expr,value)
                    assertions=e.get('assertions',{})
                    count=assertions.get('reportedExceptionCount',0)
                    output(cid+':'+program+':diagnostics','com.watabou.noosa.Game.reported.size()',count)
                    if count:
                        output(cid+':diagnosticType','com.watabou.noosa.Game.reported.get(0).getClass().getName()',assertions['reportedExceptionType'])
                        output(cid+':diagnosticMessage','com.watabou.noosa.Game.reported.get(0).getMessage()',assertions['reportedExceptionMessage'])
                continue
            raise ValueError('RNG input has no supported program: '+cid)

    pathfile=fixture/'path/cases.json'
    if pathfile.exists():
        doc=json.loads(pathfile.read_text(encoding='utf8'))
        for case in doc['cases']:
            i,e,cid=case['input'],case['expected'],case['caseId']
            if 'calls' in i:
                results={row['callId']:row for row in e['results']}
                distances={row['callId']:row['rows'] for row in e['distanceAfterCall']}
                statements.append('{')
                mapnames={}
                for n,(mapid,m) in enumerate(i['maps'].items()):
                    mask=[ch!='#' for row in m['rows'] for ch in row]
                    assert len(mask)==int(m['width'])*int(m['height'])
                    name='map'+str(n);mapnames[mapid]=name
                    statements.append('boolean[] '+name+'=new boolean[]{'+','.join(str(v).lower() for v in mask)+'};')
                for call in i['calls']:
                    row=results[call['callId']];method=call['api'].split('.')[-1].split('(')[0]
                    label=cid+':'+call['callId'];args=call['args']
                    if method=='setMapSize':
                        statements.append(f'PathFinder.setMapSize({int(args[0])},{int(args[1])});')
                        output(label,'"void"','void')
                    elif method=='find':
                        name='path'+call['callId'];mask=mapnames[call['mapId']]
                        if 'throws' in row['value']:
                            error=row['value']['throws']
                            statements.append('try { PathFinder.find('+str(int(args[0]))+','+str(int(args[1]))+','+mask+'); System.out.println('+literal(label+'|NO_EXCEPTION')+'); } catch(Throwable problem) { System.out.println('+literal(label+'|')+'+problem.getClass().getName()+"|"+problem.getMessage()); }')
                            expected.append(label+'|'+error['type']+'|'+error['message'])
                            continue
                        statements.append(f'PathFinder.Path {name}=PathFinder.find({int(args[0])},{int(args[1])},{mask});')
                        path=row['value']['path'];cells=path['cells'] if path is not None else None
                        output(label,name+'==null ? "null" : '+name+'.toString()',str(cells) if cells is not None else 'null')
                    elif method=='getStep':
                        mask=mapnames[call['mapId']]
                        output(label,f'PathFinder.getStep({int(args[0])},{int(args[1])},{mask})',row['value']['getStep']['cell'])
                    else: raise ValueError(method)
                    if call['callId'] in distances:
                        values=[v for row in distances[call['callId']] for v in row]
                        output(label+':distance','java.util.Arrays.toString(PathFinder.distance)',str(values))
                statements.append('}')
                continue
            raise ValueError('PATH input has no supported call program: '+cid)

    fovfile=fixture/'fov/cases.json'
    if fovfile.exists():
        doc=json.loads(fovfile.read_text(encoding='utf8'))
        for case in doc['cases']:
            i,e,cid=case['input'],case['expected'],case['caseId']
            rows=doc['maps'][i['mapId']]['rows']
            w,h=int(i['width']),int(i['height'])
            mask=[ch=='#' for row in rows for ch in row]
            assert len(mask)==w*h
            statements.append('{ boolean[] blocking=new boolean[]{'+','.join(str(v).lower() for v in mask)+'};')
            statements.append(f'boolean[] fov=new boolean[{w*h}];')
            if i['visibleArrayBeforeCall']=='all cells true (stale output)':
                statements.append('java.util.Arrays.fill(fov,true);')
            statements.append('ShadowCaster.castShadow('+','.join(str(v) for v in [int(i['source']['x']),int(i['source']['y']),w])+',fov,blocking,'+str(int(i['distance']))+');')
            statements.append('StringBuilder bits=new StringBuilder(); for(boolean v:fov) bits.append(v?\'1\':\'0\');')
            output(cid+':bitmap','bits.toString()',''.join(e['visibleBitmap']).replace('o','1').replace('.','0'))
            statements.append('}')

    # Split methods keep javac's method bytecode limit independent of fixture size.
    chunks=[]; current=[]; depth=0
    for line in statements:
        current.append(line)
        depth+=line.count('{')-line.count('}')
        if (len(current)>90 or sum(map(len,current))>24000) and depth==0:
            chunks.append(current);current=[]
    if current: chunks.append(current)
    text='import com.watabou.utils.Random; import com.watabou.utils.PathFinder; import com.shatteredpixel.shatteredpixeldungeon.mechanics.ShadowCaster; public class IndependentReplay {\n'
    text+='public static void main(String[] args) { '+''.join('part'+str(n)+'();' for n in range(len(chunks)))+'}\n'
    for n,chunk in enumerate(chunks): text+='static void part'+str(n)+'(){\n'+'\n'.join(chunk)+'\n}\n'
    text+='}\n'
    source=root/'IndependentReplay.java'; source.write_text(text,encoding='utf8')
    classes=root/'replay-classes';classes.mkdir(exist_ok=True)
    stubroot=root/'replay-stubs';stubroot.mkdir(exist_ok=True)
    game=stubroot/'Game.java'
    game.write_text('package com.watabou.noosa; public final class Game { public static final java.util.List<Throwable> reported=new java.util.ArrayList<>(); public static void reportException(Throwable e) { reported.add(e); } }',encoding='utf8')
    spd=stubroot/'ShatteredPixelDungeon.java'
    spd.write_text('package com.shatteredpixel.shatteredpixeldungeon; public final class ShatteredPixelDungeon { public static void reportException(Throwable e) { com.watabou.noosa.Game.reportException(e); } }',encoding='utf8')
    originals=sources
    compilation=subprocess.run([str(jdk/'javac.exe'),'-encoding','UTF-8','-d',str(classes),*map(str,originals),str(game),str(spd),str(source)],stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (root/'javac.log').write_bytes(compilation.stdout)
    if compilation.returncode:
        raise ValueError('Independent JVM compilation failed; see '+str(root/'javac.log'))
    execution=subprocess.run([str(jdk/'java.exe'),'-cp',str(classes),'IndependentReplay'],stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    (root/'java.log').write_bytes(execution.stdout)
    if execution.returncode:
        raise ValueError('Independent JVM execution failed; see '+str(root/'java.log'))
    out=execution.stdout.decode().splitlines()
    if out != expected:
        difference=next(((a,b) for a,b in zip(expected,out) if a!=b),('line count',len(expected),len(out)))
        raise ValueError('Independent JVM replay mismatch: '+str(difference))
    (root/'actual-replay.txt').write_text('\n'.join(out)+'\n',encoding='utf8')
    result={'comparisonCount':len(out),'matched':True,'omitted':omitted}
    (root/'replay-result.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
    return result
