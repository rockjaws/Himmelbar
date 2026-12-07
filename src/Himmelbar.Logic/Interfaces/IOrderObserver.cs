using Himmelbar.Logic.Models;

namespace Himmelbar.Logic.Interfaces;

/// <summary>
/// The observer interface of the Observer pattern (IOrderObserver in the class diagram).
/// Order calls OnOrderUpdated on every attached observer when the order changes.
/// Order therefore never knows about the user interfaces - it only knows this interface.
/// Realized by GuestNotifier (the guest's phone) and BarDisplayNotifier (the bar's order screen).
/// </summary>
public interface IOrderObserver
{
    void OnOrderUpdated(Order order);
}
