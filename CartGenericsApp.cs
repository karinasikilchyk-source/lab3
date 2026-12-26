using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CartGenericsApp
{
    // =========================================================
    // 1. ІНТЕРФЕЙС ТА МОДЕЛЬ ТОВАРУ
    // =========================================================
    public interface IPriced
    {
        string Name { get; }
        decimal Price { get; }
    }

    public class Product : IPriced
    {
        public string Name { get; }
        public decimal Price { get; }

        public Product(string name, decimal price)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Назва товару не може бути порожньою.", nameof(name));
            if (price < 0)
                throw new ArgumentOutOfRangeException(nameof(price), "Ціна не може бути від'ємною.");

            Name = name.Trim();
            Price = price;
        }
    }

    // =========================================================
    // 2. АРГУМЕНТИ ПОДІЇ (ЗА СТАНДАРТНИМ ШАБЛОНОМ .NET)
    // =========================================================
    public class TotalChangedEventArgs : EventArgs
    {
        public decimal OldTotal { get; }
        public decimal NewTotal { get; }

        public TotalChangedEventArgs(decimal oldTotal, decimal newTotal)
        {
            OldTotal = oldTotal;
            NewTotal = newTotal;
        }
    }

    // =========================================================
    // 3. УЗАГАЛЬНЕНИЙ КЛАС КОШИКА
    // =========================================================
    public class Cart<T> where T : IPriced
    {
        private readonly List<T> _items = new();
        private Func<decimal, decimal>? _discountRule;

        public event EventHandler<TotalChangedEventArgs>? TotalChanged;

        public int Count => _items.Count;
        public bool HasDiscount => _discountRule is not null;

        public void Add(T item)
        {
            decimal oldTotal = GetTotal();
            _items.Add(item);
            decimal newTotal = GetTotal();
            OnTotalChanged(new TotalChangedEventArgs(oldTotal, newTotal));
        }

        public bool Remove(string name)
        {
            int index = _items.FindIndex(x =>
                string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

            if (index < 0) return false;

            decimal oldTotal = GetTotal();
            _items.RemoveAt(index);
            decimal newTotal = GetTotal();
            OnTotalChanged(new TotalChangedEventArgs(oldTotal, newTotal));
            return true;
        }

        public decimal GetSubtotal()
        {
            decimal sum = 0m;
            foreach (T item in _items)
            {
                sum += item.Price;
            }
            return sum;
        }

        public decimal GetTotal()
        {
            decimal subtotal = GetSubtotal();
            decimal discounted = _discountRule?.Invoke(subtotal) ?? subtotal;
            return discounted < 0m ? 0m : discounted;
        }

        public void ForEach(Action<T> action)
        {
            foreach (T item in _items)
            {
                action(item);
            }
        }

        public void SetDiscount(Func<decimal, decimal>? discount)
        {
            decimal oldTotal = GetTotal();
            _discountRule = discount;
            decimal newTotal = GetTotal();
            OnTotalChanged(new TotalChangedEventArgs(oldTotal, newTotal));
        }

        protected virtual void OnTotalChanged(TotalChangedEventArgs e) => TotalChanged?.Invoke(this, e);
    }

    // =========================================================
    // 4. ГОЛОВНА ПРОГРАМА ТА КОНСОЛЬНЕ МЕНЮ
    // =========================================================
    internal class Program
    {
        private const decimal FreeShippingThreshold = 1000m;

        static void Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            var promoCodes = new Dictionary<string, Func<decimal, decimal>>(StringComparer.OrdinalIgnoreCase)
            {
                ["SALE10"] = total => total * 0.9m,
                ["MINUS100"] = total => Math.Max(total - 100m, 0m),
                ["BIG20"] = total => total >= 2000m ? total * 0.8m : total
            };

            var cart = new Cart<Product>();

            // Початкове заповнення до підписки на подію
            cart.Add(new Product("Кабель USB-C", 250m));

            // Підписник 1 — іменований метод
            cart.TotalChanged += OnCartTotalChanged;

            // Підписник 2 — лямбда-вираз (повідомлення про безкоштовну доставку)
            cart.TotalChanged += (_, e) =>
            {
                if (e.NewTotal >= FreeShippingThreshold)
                    Console.WriteLine("Доставка безкоштовна!");
                else
                    Console.WriteLine($"До безкоштовної доставки: {FreeShippingThreshold - e.NewTotal:F2} грн");
            };

            bool isRunning = true;
            while (isRunning)
            {
                Console.WriteLine("\n=== КОШИК ІНТЕРНЕТ-МАГАЗИНУ (ВАРІАНТ 1) ===");
                Console.WriteLine("1. Вихід");
                Console.WriteLine("2. Додати товар");
                Console.WriteLine("3. Прибрати товар");
                Console.WriteLine("4. Показати кошик");
                Console.WriteLine("5. Ввести промокод");
                Console.WriteLine("6. Скасувати промокод");

                int choice = ReadInt("Оберіть пункт (1–6): ", 1, 6);

                isRunning = choice switch
                {
                    1 => false,
                    2 => HandleAddProduct(cart),
                    3 => HandleRemoveProduct(cart),
                    4 => HandleShowCart(cart),
                    5 => HandleApplyPromo(cart, promoCodes),
                    6 => HandleClearPromo(cart),
                    _ => true
                };
            }

            Console.WriteLine("Роботу завершено.");
        }

        // Підписник 1 (іменований метод)
        static void OnCartTotalChanged(object? sender, TotalChangedEventArgs e)
        {
            Console.WriteLine($"[Сума змінилася: {e.OldTotal:F2} -> {e.NewTotal:F2} грн] Сума: {e.NewTotal:F2} грн.");
        }

        static bool HandleAddProduct(Cart<Product> cart)
        {
            string name = ReadNonEmpty("Назва товару: ");
            decimal price = ReadDecimal("Ціна (грн): ", min: 0m);

            cart.Add(new Product(name, price));
            Console.WriteLine("Товар додано.");
            return true;
        }

        static bool HandleRemoveProduct(Cart<Product> cart)
        {
            if (cart.Count == 0)
            {
                Console.WriteLine("Кошик порожній.");
                return true;
            }

            string name = ReadNonEmpty("Назва товару для видалення: ");
            if (cart.Remove(name))
                Console.WriteLine("Товар видалено.");
            else
                Console.WriteLine("Товар з такою назвою не знайдено.");

            return true;
        }

        static bool HandleShowCart(Cart<Product> cart)
        {
            Console.WriteLine("\n--- Вміст кошика ---");
            if (cart.Count == 0)
            {
                Console.WriteLine("Кошик порожній.");
                return true;
            }

            int index = 1;
            // Лямбда-вираз як Action<T> для ForEach
            cart.ForEach(p => Console.WriteLine($"{index++}. {p.Name} — {p.Price:F2} грн"));

            Console.WriteLine($"Підсумок без знижки: {cart.GetSubtotal():F2} грн");
            Console.WriteLine($"До сплати{(cart.HasDiscount ? " (зі знижкою)" : "")}: {cart.GetTotal():F2} грн");
            return true;
        }

        static bool HandleApplyPromo(Cart<Product> cart, Dictionary<string, Func<decimal, decimal>> promoCodes)
        {
            string code = ReadNonEmpty("Введіть промокод (SALE10, MINUS100, BIG20): ");
            if (promoCodes.TryGetValue(code, out var rule))
            {
                cart.SetDiscount(rule);
                Console.WriteLine($"Промокод {code.ToUpperInvariant()} застосовано.");
            }
            else
            {
                Console.WriteLine("Невідомий промокод.");
            }
            return true;
        }

        static bool HandleClearPromo(Cart<Product> cart)
        {
            cart.SetDiscount(null);
            Console.WriteLine("Промокод скасовано.");
            return true;
        }

        static string ReadNonEmpty(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string? input = Console.ReadLine()?.Trim();
                if (!string.IsNullOrWhiteSpace(input))
                    return input;
                Console.WriteLine("Значення не може бути порожнім.");
            }
        }

        static decimal ReadDecimal(string prompt, decimal min = decimal.MinValue)
        {
            while (true)
            {
                Console.Write(prompt);
                string? input = Console.ReadLine()?.Trim().Replace(',', '.');
                if (decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)
                    && value >= min)
                {
                    return value;
                }
                Console.WriteLine($"Некоректне число. Введіть значення >= {min}.");
            }
        }

        static int ReadInt(string prompt, int min, int max)
        {
            while (true)
            {
                Console.Write(prompt);
                string? input = Console.ReadLine()?.Trim();
                if (int.TryParse(input, out int value) && value >= min && value <= max)
                    return value;
                Console.WriteLine($"Некоректне значення. Введіть ціле число від {min} до {max}.");
            }
        }
    }
}
