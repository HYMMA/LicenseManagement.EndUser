using LicenseManagement.EndUser.Exceptions;
using LicenseManagement.EndUser.License.Handlers;
using System;
using System.Threading.Tasks;

namespace LicenseManagement.EndUser.Computer.Handlers
{
    internal class ComputerIdValidatorHandler : LicenseValidationHandler
    {
        /// <summary>
        /// validates that the computer macAddress matches the one noted in license and sets the next handler to <see cref="LicenseStatusHandler"/> or <see cref="UnregisterReceiptHandler"/>
        /// </summary>
        public ComputerIdValidatorHandler()
        {

        }

        string GetErrText(LicHandlingContext context) =>
            $"computer id(s) do not match. {ComputerId.Instance.EffectiveMachineId} (legacy {ComputerId.Instance.MachineId}) and {context.LicenseModel.Computer.MacAddress}";

        private bool IsNameValid(LicHandlingContext context)
        {
            var inLicense = context.LicenseModel.Computer.MacAddress;
            //license data in the wild may carry either the v2 id (MachineGuid) or
            //the v1 id (ProcessorId+baseboard serial) — both identify this machine.
            return string.Equals(ComputerId.Instance.EffectiveMachineId, inLicense, StringComparison.OrdinalIgnoreCase)
                || string.Equals(ComputerId.Instance.MachineId, inLicense, StringComparison.OrdinalIgnoreCase);
        }

        private void SetNextHandler(LicHandlingContext context)
        {
            if (IsNameValid(context))
            {
                // A test-mode license (LiveMode false) is refused at launch and install unless the
                // vendor's code opted in; this runs before LastLicenseHandler, so a refused license
                // from the server is never written and the file already there stays. Uninstall's
                // first pass is let through: it grants nothing, it only frees this computer's seat.
                // Its second pass (the re-fetch after the PATCH, run as Launch) ends as a success
                // with nothing written: the seat is already free.
                if (context.ContextEnvironment != HandlerStrategy.UnInstall &&
                    context.PublisherPreferences.RefusesTestMode(context.LicenseModel))
                {
                    if (context.SeatFreed)
                        SetNext(new SeatFreedHandler());
                    else
                        SetNextError(context, new TestModeLicenseException());
                    return;
                }
                switch (context.ContextEnvironment)
                {
                    case HandlerStrategy.UnInstall:
                        SetNext(new UnregisterReceiptHandler()); //during unregister the validity does not matter. Just remove this computer form server.
                        return;
                    case HandlerStrategy.Install:
                        SetNext(new LastLicenseHandler());       //we do not care if license is valid during install. Just get it form server on this computer.
                        return;
                    default:
                        SetNext(new LicenseStatusHandler());      //this will check if license is valid during launch.
                        return;
                }
            }
            else
            {
                SetNextError(context, new ComputerNameException(GetErrText(context)));
            }
        }

        public override void HandleContext(LicHandlingContext context)
        {
            SetNextHandler(context);
            nextHandler.HandleContext(context);
        }

        public override Task HandleContextAsync(LicHandlingContext context)
        {
            SetNextHandler(context);
            return nextHandler.HandleContextAsync(context);
        }

        /// <summary>
        /// Ends an uninstall whose re-fetched license is a refused test-mode one: the seat is
        /// already free, so it reports success and writes nothing.
        /// </summary>
        sealed class SeatFreedHandler : LicenseValidationHandler
        {
            public override void HandleContext(LicHandlingContext context)
                => context.RaiseOnLicenseHandledSuccessfully();

            public override Task HandleContextAsync(LicHandlingContext context)
            {
                context.RaiseOnLicenseHandledSuccessfully();
                return Task.CompletedTask;
            }
        }
    }
}
