import os, sys
OUT = os.environ.get('KIT3_OUT', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out'))
os.makedirs(OUT, exist_ok=True)
here = os.path.dirname(os.path.abspath(__file__))
path = sys.argv[1]
src = open(path).read()
table = open(os.path.join(OUT, 'table.cs.txt')).read().rstrip('\n')
start = src.index('        {\n', src.index('Pieces =')) + len('        {\n')
end = src.index('        };', start)
src = src[:start] + table + '\n' + src[end:]
open(path, 'w').write(src)
print('ok', table.count('\n') + 1)
