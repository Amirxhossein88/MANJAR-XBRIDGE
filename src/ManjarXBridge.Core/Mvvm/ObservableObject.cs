using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ManjarXBridge.Core.Mvvm
{
    /// <summary>Minimal INotifyPropertyChanged base type shared by all view models.</summary>
    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Raise([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool Set<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(field, value))
            {
                return false;
            }
            field = value;
            Raise(propertyName);
            return true;
        }
    }
}
