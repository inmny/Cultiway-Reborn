        if(basis=="v4.carry_doom"){
          var pupil=Human(ground,1,"受教者");Begin(person,pupil,2);Stay(pupil.Base,origin+Vector2.up*2);
          var u=Qiyun.Read(pupil,out _);u.Burden=10;pupil.GetOrAddComponent<Qiyun>()=u;
        }
        if(basis=="v4.eat_hill"){
          var meal="v4.siphon";Learn(person,meal);
          Check(ActiveAbilityService.TryUse(person,ResolveMove(person,meal),new ActiveAbilityTarget(null,aim,attackKingdom:a.kingdom),ActiveAbilityUseOrigin.Script),"吞灵未出");
          await RunFor(3);
          Check(Stock(person,i)>0,"灵气未入腹");
          Ready(b,center+Vector2.right*40);
          GroundAt(2).setTileTypes(TileLibrary.hills,null,true);point=center+Vector2.right*2;
        }
        if(basis=="v4.refine_meal"){
          person.GetComponent<PracticeReserve>().Stomach=11;person.GetComponent<PracticeReserve>().Flavour=2;
          person.GetCultisys<Xian>().wakan=30;
        }
        if(basis=="v4.eat_relic"){
          var target=b.GetExtend();
          var strength=new BaseStats();strength[nameof(WorldboxGame.BaseStats.DivineSense)]=260000;
          target.GetOrAddComponent<PermanentStats>()=new PermanentStats{Stats=strength};target.MarkCultiwayStatsDirty();b.setStatsDirty();
          Focus(target,260000);var relic=Banner(target);Wear(target,relic);
          var storage=relic.GetComponent<ArtifactStorageState>();
          ArtifactStorageOperations.Configure(ref storage,ArtifactStorageOperations.Wakan,12);
          ArtifactStorageOperations.Store(ref storage,ArtifactStorageOperations.Wakan,9);relic.GetComponent<ArtifactStorageState>()=storage;
        }
