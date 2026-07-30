namespace Production.Core
{
    /// <summary>
    /// Пара «ресурс + количество». Единица обмена между планировщиком, исполнителем и UI.
    /// </summary>
    public readonly struct ResourceAmount
    {
        public ResourceAmount(ResourceId resource, int amount)
        {
            Resource = resource;
            Amount = amount;
        }

        public ResourceId Resource { get; }

        public int Amount { get; }

        public override string ToString() => $"{Resource} x{Amount}";
    }
}
