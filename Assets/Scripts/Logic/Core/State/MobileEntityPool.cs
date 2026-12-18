using System;
using System.Collections.Generic;

namespace Game.Logic
{
    internal sealed class MobileEntityPool<T> where T : MobileEntity
    {
        private readonly Stack<T> available;
        private readonly Func<T> create;
        private readonly int growth;

        public int Count => available.Count;

        public MobileEntityPool(int initialCount, Func<T> create, int growth = 1)
        {
            this.create = create;
            this.growth = growth;
            available = new Stack<T>(initialCount);
            Expand(initialCount);
        }

        private void Expand(int count)
        {
            for (int i = 0; i < count; i++)
                available.Push(create());
        }

        public T Rent(string id, Cell position, Stats stats, CombatBase combat)
        {
            if (available.Count == 0)
                Expand(growth);

            // При ошибке инициализации экземпляр остаётся в пуле.
            T entity = available.Peek();
            entity.Activate(id, position, stats, combat);
            return available.Pop();
        }

        public void Return(T entity)
        {
            entity.Release();
            available.Push(entity);
        }
    }
}
