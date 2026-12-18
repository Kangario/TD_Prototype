using System.Collections.Generic;

namespace Game.Logic
{
    public sealed class OrderStack
    {
        private enum OrderType { Move, Attack, Skill }

        private readonly struct Order
        {
            private readonly OrderType type;
            private readonly BaseEntity actor;
            private readonly BaseEntity target;
            private readonly long actorVersion;
            private readonly long targetVersion;
            private readonly Cell destination;
            private readonly int slot;

            public Order(OrderType type, BaseEntity actor, BaseEntity target = null,
                Cell destination = default, int slot = 0)
            {
                this.type = type;
                this.actor = actor;
                this.target = target;
                actorVersion = actor.SpawnVersion;
                targetVersion = target?.SpawnVersion ?? 0;
                this.destination = destination;
                this.slot = slot;
            }

            public void Execute()
            {
                // Ссылка на объект может уже принадлежать другому юниту из пула.
                if (actor.SpawnVersion != actorVersion || (target != null && target.SpawnVersion != targetVersion))
                    return;

                switch (type)
                {
                    case OrderType.Move: ((MobileEntity)actor).MoveTo(destination); break;
                    case OrderType.Attack:
                        if (actor is Characters hero)
                            hero.Engagement.Order(target);
                        else
                            actor.Attack(target);
                        break;
                    case OrderType.Skill:
                        if (actor is Characters caster && slot >= 0)
                            caster.Engagement.Order(target, slot);
                        else
                            ((MobileEntity)actor).UseSkill(slot, target);
                        break;
                }
            }
        }

        private readonly Stack<Order> orders = new();
        private readonly Room room;

        internal OrderStack(Room room)
        {
            this.room = room;
        }

        public void PushMove(MobileEntity entity, Cell destination)
        {
            if (room.IsActive(entity))
                orders.Push(new Order(OrderType.Move, entity, destination: destination));
        }

        public void PushAttack(BaseEntity entity, BaseEntity target)
        {
            if (room.IsActive(entity) && room.IsActive(target))
                orders.Push(new Order(OrderType.Attack, entity, target));
        }

        public void PushSkill(MobileEntity entity, int slot, BaseEntity target)
        {
            if (room.IsActive(entity) && room.IsActive(target))
                orders.Push(new Order(OrderType.Skill, entity, target, slot: slot));
        }

        internal void ExecuteAll()
        {
            while (orders.Count > 0)
                orders.Pop().Execute();
        }
    }
}
