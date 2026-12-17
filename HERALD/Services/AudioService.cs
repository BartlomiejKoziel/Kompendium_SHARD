using System;
using System.Media;
using System.Threading.Tasks;

namespace HERALD.Services;

public class AudioService
{
    public void PlayAlarm()
    {
        Task.Run(() =>
        {
            try
            {
                SystemSounds.Exclamation.Play();
            }
            catch { }
        });
    }

    public void PlayPanic()
    {
        Task.Run(() =>
        {
            try
            {
                SystemSounds.Beep.Play();
            }
            catch { }
        });
    }

    public void PlaySuccess()
    {
        Task.Run(() =>
        {
            try
            {
                SystemSounds.Asterisk.Play();
            }
            catch { }
        });
    }

    public void PlayFailure()
    {
        Task.Run(() =>
        {
            try
            {
                SystemSounds.Hand.Play();
            }
            catch { }
        });
    }

    public void PlayClick()
    {
        Task.Run(() =>
        {
            try
            {
                SystemSounds.Beep.Play();
            }
            catch { }
        });
    }
}
