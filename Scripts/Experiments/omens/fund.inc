Focus(door,18);
Call(fortune,"Advance",WorldboxGame.I.SpiritVeins);
// 预置充足的真实储备，便于核对认主后的天命支出。
fortune.Heaven.Stock.Value=fortune.Heaven.Stock.Capacity;
fortune.Land(door).Stock.Value=fortune.Land(door).Stock.Capacity;
