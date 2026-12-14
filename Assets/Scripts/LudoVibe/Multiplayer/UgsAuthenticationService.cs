using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace LudoVibe
{
    public readonly struct AuthEnsureResult
    {
        public readonly bool Succeeded;
        public readonly string PlayerId;
        public readonly string FailureReason;

        public AuthEnsureResult(bool succeeded, string playerId, string failureReason)
        {
            Succeeded = succeeded;
            PlayerId = playerId ?? string.Empty;
            FailureReason = failureReason ?? string.Empty;
        }
    }

    /// <summary>
    /// Single-flight authentication coordinator that reuses the startup PlayerAuthentication flow
    /// without double-initializing UGS or launching duplicate sign-in calls.
    /// </summary>
    public sealed class UgsAuthenticationService
    {
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private Task<AuthEnsureResult> _inFlightTask;

        public bool IsSignedIn
        {
            get
            {
                if (LudoVibeApp.SuppressLiveServicesForTests) return false;
                try
                {
                    return UnityServices.State == ServicesInitializationState.Initialized &&
                           AuthenticationService.Instance.IsSignedIn;
                }
                catch
                {
                    return false;
                }
            }
        }

        public string PlayerId
        {
            get
            {
                if (!IsSignedIn) return string.Empty;
                try { return AuthenticationService.Instance.PlayerId ?? string.Empty; }
                catch { return string.Empty; }
            }
        }

        public string LastError { get; private set; } = string.Empty;

        public Task<AuthEnsureResult> EnsureSignedInAsync()
        {
            if (LudoVibeApp.SuppressLiveServicesForTests)
            {
                LastError = "Live UGS services suppressed in test sandbox.";
                return Task.FromResult(new AuthEnsureResult(false, string.Empty, LastError));
            }

            if (IsSignedIn)
            {
                LastError = string.Empty;
                return Task.FromResult(new AuthEnsureResult(true, PlayerId, string.Empty));
            }

            lock (_gate)
            {
                if (_inFlightTask == null || _inFlightTask.IsCompleted)
                    _inFlightTask = EnsureSignedInInternalAsync();
                return _inFlightTask;
            }
        }

        private async Task<AuthEnsureResult> EnsureSignedInInternalAsync()
        {
            await _gate.WaitAsync();
            try
            {
                if (LudoVibeApp.SuppressLiveServicesForTests)
                {
                    LastError = "Live UGS services suppressed in test sandbox.";
                    return new AuthEnsureResult(false, string.Empty, LastError);
                }

                // 1. Always await the existing BeforeSceneLoad startup sign-in task first
                if (Application.isPlaying)
                {
                    try { await PlayerAuthentication.SignedIn; }
                    catch { /* Fallback to explicit check/retry below */ }
                }

                // 2. Reuse existing identity if startup sign-in already succeeded
                if (UnityServices.State == ServicesInitializationState.Initialized &&
                    AuthenticationService.Instance.IsSignedIn)
                {
                    LastError = string.Empty;
                    return new AuthEnsureResult(true, AuthenticationService.Instance.PlayerId, string.Empty);
                }

                // 3. Offline boot recovery: initialize (if needed) and sign in anonymously once
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                {
                    await UnityServices.InitializeAsync();
                }
                else
                {
                    int waitMs = 0;
                    while (UnityServices.State == ServicesInitializationState.Initializing && waitMs < 6000)
                    {
                        await Task.Delay(50);
                        waitMs += 50;
                    }
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                if (AuthenticationService.Instance.IsSignedIn)
                {
                    LastError = string.Empty;
                    return new AuthEnsureResult(true, AuthenticationService.Instance.PlayerId, string.Empty);
                }

                LastError = "Unable to verify player identity. Check internet connection and try again.";
                return new AuthEnsureResult(false, string.Empty, LastError);
            }
            catch (Exception e)
            {
                LastError = $"Connection error while signing in: {e.Message}";
                Debug.LogWarning($"[LudoVibe.Online] UGS auth ensure failed: {e.Message}");
                return new AuthEnsureResult(false, string.Empty, LastError);
            }
            finally
            {
                _gate.Release();
            }
        }
    }
}
