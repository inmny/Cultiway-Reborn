        // 第一人的原站位距内沿仅一线，其后留三人。修为与词条只能改火口，不能改试招者脚点。
        var recipients=new List<Actor>();
        var firstFeet=new List<float>();
        var lastFeet=new List<float>();
        float fireWidth=0;
        if(sample.id=="v4.flame_ring"){
            recipients.Add(target);
            foreach(float gap in new[]{4.09f,5.32f,6.71f}){
                var walker=Make(source+Vector2.right*gap,Actors.Gui.id);
                if(walker.kingdom!=target.kingdom)walker.setKingdom(target.kingdom);
                walker.addAggro(caster);caster.addAggro(walker);
                recipients.Add(walker);
            }
            if(__WALL__)Tile(source+Vector2.right*1.32f).setTileTypes(TileLibrary.soil_low,TopTileLibrary.wall_iron,true);
            Call(World.world.sim_object_zones,"recalc");
            firstFeet.AddRange(recipients.Select(z=>Vector2.Distance(z.current_position,source)));
        }
