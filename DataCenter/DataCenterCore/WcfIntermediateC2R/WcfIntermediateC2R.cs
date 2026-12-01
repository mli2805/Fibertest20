using System;
using Iit.Fibertest.Dto;
using Iit.Fibertest.Graph;
using Iit.Fibertest.UtilsLib;
using Iit.Fibertest.Graph.RtuOccupy;

namespace Iit.Fibertest.DataCenterCore
{
    public partial class WcfIntermediateC2R
    {
        private readonly IMyLog _logFile;
        private readonly Model _writeModel;
        private readonly EventStoreService _eventStoreService;
        private readonly ClientsCollection _clientsCollection;
        private readonly RtuOccupations _rtuOccupations;
        private readonly SorFileRepository _sorFileRepository;
        private readonly RtuStationsRepository _rtuStationsRepository;
        private readonly BaseRefsCheckerOnServer _baseRefsChecker;
        private readonly LongOperationsData _longOperationsData;
        private readonly BaseRefLandmarksTool _baseRefLandmarksTool;
        private readonly IFtSignalRClient _ftSignalRClient;
        private readonly ClientToRtuTransmitter _clientToRtuTransmitter;
        private readonly ClientToRtuVeexTransmitter _clientToRtuVeexTransmitter;
        private readonly ClientToLinuxRtuHttpTransmitter _clientToLinuxRtuHttpTransmitter;

        private readonly DoubleAddress _serverDoubleAddress;

        public WcfIntermediateC2R(IniFile iniFile, IMyLog logFile,
            Model writeModel, EventStoreService eventStoreService,
            ClientsCollection clientsCollection, RtuOccupations rtuOccupations,
            SorFileRepository sorFileRepository, RtuStationsRepository rtuStationsRepository,
            BaseRefsCheckerOnServer baseRefsChecker, LongOperationsData longOperationsData,
            BaseRefLandmarksTool baseRefLandmarksTool, IFtSignalRClient ftSignalRClient,
            ClientToRtuTransmitter clientToRtuTransmitter, ClientToRtuVeexTransmitter clientToRtuVeexTransmitter,
            ClientToLinuxRtuHttpTransmitter clientToLinuxRtuHttpTransmitter)
        {
            _logFile = logFile;
            _writeModel = writeModel;
            _eventStoreService = eventStoreService;
            _clientsCollection = clientsCollection;
            _rtuOccupations = rtuOccupations;
            _sorFileRepository = sorFileRepository;
            _rtuStationsRepository = rtuStationsRepository;
            _baseRefsChecker = baseRefsChecker;
            _longOperationsData = longOperationsData;
            _baseRefLandmarksTool = baseRefLandmarksTool;
            _ftSignalRClient = ftSignalRClient;
            _clientToRtuTransmitter = clientToRtuTransmitter;
            _clientToRtuVeexTransmitter = clientToRtuVeexTransmitter;
            _clientToLinuxRtuHttpTransmitter = clientToLinuxRtuHttpTransmitter;

            _serverDoubleAddress = iniFile.ReadDoubleAddress((int)TcpPorts.ServerListenToRtu);
        }

        private bool TryToGetClientAndOccupyRtu<T>(string connectionId, Guid rtuId, RtuOccupation occupation,
            out T response) where T : RequestAnswer, new()
        {
            response = new T();

            var clientStation = _clientsCollection.Get(connectionId);
            if (clientStation == null)
            {
                _logFile.AppendLine($"Client's connection {connectionId} not found");
                response.ReturnCode = ReturnCode.NoSuchClientStation;
                return false;
            }

            var userName = clientStation.UserName;
            _logFile.AppendLine($"Client {userName} sent {occupation} request for {rtuId.First6()}");

            if (!_rtuOccupations.TrySetOccupation(rtuId, occupation, userName, out RtuOccupationState currentState))
            {
                response = new T() { ReturnCode = ReturnCode.RtuIsBusy, RtuOccupationState = currentState, UserName = userName };
                return false;
            }
            response = new T() { ReturnCode = ReturnCode.Ok, RtuOccupationState = currentState, UserName = userName };
            return true;
        }

        private bool TryToGetClient<T>(string connectionId, Guid rtuId, RtuOccupation occupation,
                 out T response) where T : RequestAnswer, new()
        {
            response = new T();

            var clientStation = _clientsCollection.Get(connectionId);
            if (clientStation == null)
            {
                _logFile.AppendLine($"Client's connection {connectionId} not found");
                response.ReturnCode = ReturnCode.NoSuchClientStation;
                return false;
            }

            var userName = clientStation.UserName;
            _logFile.AppendLine($"Client {userName} sent {occupation} request for {rtuId.First6()}");

            return true;
        }

        // к этому моменту модель рту уже известна, но тогда надо прокидывать её во все DTO
        // RTU4000 уже вроде не нужен никому
        private IClientToRtuTransmitter GetRtuSpecificTransmitter(int tcpPort)
        {
            switch (tcpPort)
            {
                case (int)TcpPorts.RtuListenTo:
                    return _clientToRtuTransmitter;
                // case (int)TcpPorts.RtuVeexListenTo: // 80
                //     return _clientToRtuVeexTransmitter;
                case (int)TcpPorts.RtuListenToHttp: // 11980 - уже нету
                case (int)TcpPorts.RtuBehindNginxHttp: // 80
                case (int)TcpPorts.RtuBehindNginxHttps: // 443 - ругается на сертификаты
                    return _clientToLinuxRtuHttpTransmitter;
                default:
                    _logFile.AppendLine("Incorrect TCP port!");
                    return null;
            }
        }

    }
}
