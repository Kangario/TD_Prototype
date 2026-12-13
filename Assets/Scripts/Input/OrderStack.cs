using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed class OrderStack
    {
        private readonly Stack<Action> orders = new Stack<Action>();
        private readonly Room room;

        internal OrderStack(Room room)
        {
            this.room = room;
        }

        public void PushMove(BaseEntity entity, Cell destination)
        {
            if (room.IsActive(entity))
                orders.Push(() => entity.MoveTo(destination));
        }

        public void PushAttack(BaseEntity entity, BaseEntity target)
        {
            if (room.IsActive(entity) && room.IsActive(target))
                orders.Push(() => entity.Attack(target));
        }

        public void PushSkill(BaseEntity entity, int slot, BaseEntity target)
        {
            if (room.IsActive(entity) && room.IsActive(target))
                orders.Push(() => entity.UseSkill(slot, target));
        }

        internal void ExecuteAll()
        {
            while (orders.Count > 0)
                orders.Pop().Invoke();
        }
    }
}
