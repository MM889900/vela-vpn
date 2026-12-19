import pathlib,sys
root=pathlib.Path(sys.argv[1])
with open("files.nsh","w",encoding="utf8") as out:
 for f in sorted(root.rglob("*"),key=lambda p:-len(p.parts)):
  name=str(f.relative_to(root)).replace("/","\\")
  print(('Delete' if f.is_file() else 'RMDir')+' "$INSTDIR\\'+name+'"',file=out)
