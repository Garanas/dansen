using Koken.Recipes;
using Microsoft.JSInterop;

namespace Koken.Viewer.Services;

/// <summary>The shopping list of this device. Every change starts from what is stored, so two open tabs do not
/// undo each other's.</summary>
public sealed class ListService(Browser browser) : IDisposable
{
    private DotNetObjectReference<ListService>? self;
    private Task? loading;
    private readonly SemaphoreSlim turn = new(1, 1);

    public ShoppingList List { get; private set; } = ShoppingList.New(Today);

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public bool IsExpired => List.IsExpired(Today);

    /// <summary>How many things are not in the cart yet.</summary>
    public int ToBuy => IsExpired ? 0 : List.Items().Count(i => !i.InCart);

    public event Action? Changed;

    public Task LoadAsync() => loading ??= Start();

    /// <summary>One change at a time: two that read the same list would undo each other.</summary>
    public async Task ChangeAsync(Func<ShoppingList, ShoppingList> change)
    {
        await turn.WaitAsync();
        try
        {
            await ReadAsync();
            List = change(List);
            await browser.SetAsync(ShoppingList.Key, List.ToJson());
        }
        finally
        {
            turn.Release();
        }

        Changed?.Invoke();
    }

    /// <summary>Puts something on the list; on one that has expired it starts a new list.</summary>
    public async Task AddAsync(Func<ShoppingList, ShoppingList> add)
    {
        await ChangeAsync(list => add(list.IsExpired(Today) ? ShoppingList.New(Today) : list));
        await browser.PersistAsync();
    }

    /// <summary>Another tab changed the list.</summary>
    [JSInvokable]
    public async Task Reload()
    {
        await ReadAsync();
        Changed?.Invoke();
    }

    private async Task Start()
    {
        await Reload();
        self = DotNetObjectReference.Create(this);
        await browser.OnStoredAsync(ShoppingList.Key, self);
    }

    private async Task ReadAsync() => List = ShoppingList.FromJson(await browser.GetAsync(ShoppingList.Key)) ?? ShoppingList.New(Today);

    public void Dispose()
    {
        self?.Dispose();
        turn.Dispose();
    }
}
