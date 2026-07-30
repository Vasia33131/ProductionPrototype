namespace Production.Core
{
    public enum InventoryOperationStatus
    {
        Success,

        /// <summary>Количество должно быть положительным.</summary>
        InvalidAmount,

        /// <summary>Ресурса нет в каталоге.</summary>
        UnknownResource,

        /// <summary>Через пользовательский интерфейс вручную меняются только базовые ресурсы.</summary>
        NotBasicResource,

        /// <summary>Списание ушло бы в минус.</summary>
        NotEnough,

        /// <summary>Инвентарь заблокирован на время выполнения плана.</summary>
        Locked
    }

    public readonly struct InventoryOperationResult
    {
        private InventoryOperationResult(InventoryOperationStatus status, string message)
        {
            Status = status;
            Message = message;
        }

        public InventoryOperationStatus Status { get; }

        public string Message { get; }

        public bool Success => Status == InventoryOperationStatus.Success;

        public static readonly InventoryOperationResult Ok =
            new InventoryOperationResult(InventoryOperationStatus.Success, string.Empty);

        public static InventoryOperationResult Fail(InventoryOperationStatus status, string message) =>
            new InventoryOperationResult(status, message);
    }
}
