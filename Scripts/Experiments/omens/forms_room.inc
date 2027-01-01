var flower=T("PracticeArt").GetField("Seed",F).GetValue(null);
Static("ResultArt","Show",flower,rider,enemy,null);
Check(Scenes().Contains(id)&&!Scenes().Contains(other)&&!HasResult(rider,"种念",enemy),"莲台串场");
await Frames(4);
Check(Scenes().Contains(id),"停钟仍推进");
