using System;

namespace Cultiway.Content.Autonomy;

internal static partial class PopulationRegister
{
    /// <summary>生育条件与显化选择分开。只传数值，家庭检查仍由各自的出生入口完成。</summary>
    internal readonly struct FamilyRoom(int present, int recorded, int housing, bool danger)
    {
        /// <summary>先扣去现场与名册两种居民占用的住房。</summary>
        internal int Free => (int)Math.Max(0L, (long)housing - present - recorded);

        /// <summary>本月最多能承接几对家庭。实际人数由配对和营养复核决定。</summary>
        internal int Room(int workers) => danger ? 0 : Math.Min(Free, workers / 2);

        /// <summary>普通家庭可在满员前开始入册。新村先保留现场家庭，满员后仍保留个别直接显化。</summary>
        internal bool OnLedger(int seats, uint draw)
        {
            if (Free <= 0 || danger || present < Math.Min(12, seats)) return false;
            if (present >= seats) return draw % 16 != 1 || present >= seats + 4;
            // 按现场名额占用率逐渐提高入册概率，不把一次生育机会分成两份。
            return (draw >> 8) / 16777216d < .5 * present / Math.Max(1, seats);
        }
    }

    /// <summary>同一时刻读取人数，包含创建或离开但尚未反映在原版列表里的演员。</summary>
    private static FamilyRoom SpaceFor(City city, Census book) =>
        new(OnRoll(city), book.Count, Beds(city), city.isInDanger());

    /// <summary>实验只按城市汇总瓶颈，不展开城册成员。</summary>
    internal static void Observe(City city, System.Collections.Generic.Dictionary<string, double> snapshot)
    {
        var book = Local(city);
        void Add(string key, double value)
        {
            snapshot.TryGetValue(key, out double amount);
            snapshot[key] = amount + value;
        }
        Add("town.room", SpaceFor(city, book).Free);
        Add("town.workers", book.Workers);
        Add("town.occupied", book.Jobs);
        Add("town.deficit", book.Deficit);
        Add("town.flour", book.Flour);
        Add("town.food", city.getTotalFood());
        Add("town.housing", Beds(city));
        if (city.isInDanger()) Add("town.danger", 1);
        if (book.Count == 0) Add("town.unregistered", 1);
    }
}
