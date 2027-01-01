<?xml version="1.0" encoding="utf-8"?>
<ISO15745ProfileContainer xmlns="http://www.canopenfd.org/xml/1.0"
                         xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <!-- Synthetic parser fixture. The vendor ID is an arbitrary test value. -->
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Probe device</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>Encoder</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>Device</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_Device_CANopenFD" fileName="Encoder.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <DeviceIdentity>
        <vendorID>0x1234ABCD</vendorID>
        <deviceName>Encoder</deviceName>
      </DeviceIdentity>
      <DeviceFunction>
        <capabilities>
          <label lang="en">Encoder and status</label>
          <description lang="en">One TPDO carries ten bytes of process data.</description>
        </capabilities>
      </DeviceFunction>
    </ProfileBody>
  </ISO15745Profile>
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Probe network</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>Encoder</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>CommunicationNetwork</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_CommunicationNetwork_CANopenFD" fileName="Encoder.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <ApplicationLayers>
        <CANopenFDObjectList>
          <CANopenFDDataObject index="1000" name="Device type" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Logical devices" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Encoder" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x00010196"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1001" name="Error register" objectType="7" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Errors" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1017" name="Producer heartbeat" objectType="7" dataType="06">
            <CANopenFDDataElement subIndex="00" name="Interval" dataType="06" unit="ms"
                modification="true" accessUSDO="rw" accessPDO="no" defaultValue="0" actualValue="250"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1018" name="Identity" objectType="9" dataType="23">
            <CANopenFDDataElement subIndex="00" name="Highest sub-index" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Vendor" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x1234ABCD"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1030" name="Parameter 1030" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x51500110"/>
            <CANopenFDDataElement subIndex="02" name="Value 2" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x19640110"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1032" name="Active errors" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no"/>
            <CANopenFDDataElement subIndex="01" name="Latest error" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1800" name="Parameter 1800" objectType="9" dataType="20">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="391"/>
            <CANopenFDDataElement subIndex="02" name="Value 2" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="255"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1801" name="Parameter 1801" objectType="9" dataType="20">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="647"/>
            <CANopenFDDataElement subIndex="02" name="Value 2" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="255"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1A00" name="Parameter 1A00" objectType="9" dataType="21">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x60040020"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1A01" name="Parameter 1A01" objectType="9" dataType="21">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x60040020"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6000" name="Parameter 6000" objectType="7" dataType="06">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="06" modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6004" name="Parameter 6004" objectType="7" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="07" modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6500" name="Parameter 6500" objectType="7" dataType="06">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="06" modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6501" name="Parameter 6501" objectType="7" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="07" modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6502" name="Parameter 6502" objectType="7" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
          </CANopenFDDataObject>
        </CANopenFDObjectList>
      </ApplicationLayers>
      <TransportLayers>
        <PhysicalLayer>
          <Bitrates>
            <supportedBitrates bitratesIndex="21" baseClock="40"/>
            <supportedBitrates bitratesIndex="22" baseClock="40"/>
            <supportedBitrates bitratesIndex="30" baseClock="40"/>
            <supportedBitrates bitratesIndex="31" baseClock="40"/>
          </Bitrates>
        </PhysicalLayer>
      </TransportLayers>
      <NetworkManagement>
        <CANopenFDGeneralProperties granularity="0" nrOfTxPDO="2" nrOfRxPDO="0"/>
        <deviceCommissioning nodeID="7" nodeName="Encoder" actualBitrates="21"
                             networkID="1" networkName="Lab" master="false"/>
      </NetworkManagement>
    </ProfileBody>
  </ISO15745Profile>
</ISO15745ProfileContainer>
