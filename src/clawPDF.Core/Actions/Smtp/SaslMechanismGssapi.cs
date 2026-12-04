using System;
using System.ComponentModel;
using System.Net;
using System.Threading;
using MailKit.Security;

namespace clawSoft.clawPDF.Core.Actions.Smtp
{
    /// <summary>
    ///     SASL GSSAPI (RFC 4752) with the Kerberos ticket of the signed-in Windows user, through SSPI.
    ///     Exchange calls this "Integrated Windows authentication". No password is involved.
    /// </summary>
    internal sealed class SaslMechanismGssapi : SaslMechanism
    {
        private enum State
        {
            Context,
            SecurityLayer,
            Done
        }

        private readonly string[] _targets;
        private SspiContext _context;
        private State _state = State.Context;
        private string _chosenTarget;

        /// <param name="host">Name of the SMTP server, as it is used in the service principal name.</param>
        public SaslMechanismGssapi(string host) : base(CredentialCache.DefaultNetworkCredentials)
        {
            // Exchange registers SMTP/<host>; SmtpSvc/<host> is tried as well
            _targets = new[] { "SMTP/" + host, "SmtpSvc/" + host };
        }

        public override string MechanismName => "GSSAPI";

        public override bool SupportsInitialResponse => true;

        /// <summary>The service principal name the ticket was issued for (after a successful first step).</summary>
        public string ServicePrincipalName => _chosenTarget;

        protected override byte[] Challenge(byte[] token, int startIndex, int length, CancellationToken cancellationToken)
        {
            if (IsAuthenticated) throw new InvalidOperationException();

            try
            {
                switch (_state)
                {
                    case State.Context:
                        return StepContext(token, startIndex, length);
                    case State.SecurityLayer:
                        return NegotiateSecurityLayer(token, startIndex, length);
                    default:
                        throw new InvalidOperationException();
                }
            }
            catch (Win32Exception ex)
            {
                throw new AuthenticationException("Kerberos sign-in failed: " + ex.Message, ex);
            }
        }

        private byte[] StepContext(byte[] token, int startIndex, int length)
        {
            if (_context == null) _context = new SspiContext("Kerberos", true);

            var input = Slice(token, startIndex, length);

            byte[] output;
            if (_chosenTarget == null)
            {
                // the first step also finds the ticket: try each known service principal name
                var status = 0;
                output = new byte[0];
                foreach (var target in _targets)
                {
                    status = _context.TryStep(input, target, out output);
                    if (status == SspiContext.SecEOk || status == SspiContext.SecIContinueNeeded)
                    {
                        _chosenTarget = target;
                        break;
                    }

                    if (status != SspiContext.SecETargetUnknown) break;
                }

                if (_chosenTarget == null)
                    throw new Win32Exception(status, "No Kerberos ticket for " + _targets[0]);
            }
            else
            {
                output = _context.Step(input, _chosenTarget);
            }

            if (_context.IsComplete) _state = State.SecurityLayer;
            return output;
        }

        private byte[] NegotiateSecurityLayer(byte[] token, int startIndex, int length)
        {
            var wrapped = Slice(token, startIndex, length);
            if (wrapped.Length == 0) return new byte[0]; // the server still has to send its message

            var offer = _context.Unwrap(wrapped);
            if (offer.Length != 4) throw new AuthenticationException("Unexpected GSSAPI security layer message");
            // bit 1 of the first byte: the server accepts "no security layer" (the connection is protected by TLS)
            if ((offer[0] & 1) == 0)
                throw new AuthenticationException("The server requires a GSSAPI security layer");

            // answer: no security layer (1), maximum buffer size 0, no authorization identity
            var answer = _context.Wrap(new byte[] { 1, 0, 0, 0 });
            _state = State.Done;
            IsAuthenticated = true;
            return answer;
        }

        private static byte[] Slice(byte[] token, int startIndex, int length)
        {
            if (token == null || length == 0) return new byte[0];
            var result = new byte[length];
            Buffer.BlockCopy(token, startIndex, result, 0, length);
            return result;
        }

        public override void Reset()
        {
            _context?.Dispose();
            _context = null;
            _chosenTarget = null;
            _state = State.Context;
            base.Reset();
        }
    }

    /// <summary>
    ///     SASL NTLM with the logon of the signed-in Windows user, through SSPI (no password needed).
    ///     NTLM is weaker than Kerberos: it is only used when the organisation allows it.
    /// </summary>
    internal sealed class SaslMechanismSspiNtlm : SaslMechanism
    {
        private readonly string _target;
        private SspiContext _context;

        public SaslMechanismSspiNtlm(string host) : base(CredentialCache.DefaultNetworkCredentials)
        {
            _target = "SMTP/" + host;
        }

        public override string MechanismName => "NTLM";

        public override bool SupportsInitialResponse => true;

        protected override byte[] Challenge(byte[] token, int startIndex, int length, CancellationToken cancellationToken)
        {
            if (IsAuthenticated) throw new InvalidOperationException();

            try
            {
                if (_context == null)
                {
                    _context = new SspiContext("NTLM", false);
                    return _context.Step(null, _target); // negotiate message
                }

                var challenge = new byte[length];
                Buffer.BlockCopy(token, startIndex, challenge, 0, length);
                var response = _context.Step(challenge, _target); // authenticate message
                IsAuthenticated = true;
                return response;
            }
            catch (Win32Exception ex)
            {
                throw new AuthenticationException("NTLM sign-in failed: " + ex.Message, ex);
            }
        }

        public override void Reset()
        {
            _context?.Dispose();
            _context = null;
            base.Reset();
        }
    }
}
