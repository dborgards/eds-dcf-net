<?xml version="1.0" encoding="utf-8"?>
<ISO15745ProfileContainer xmlns="http://www.canopenfd.org/xml/1.0"
                         xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <!-- Synthetic parser fixture. The vendor ID is an arbitrary test value. -->
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Services device</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>Counter</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>Device</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_Device_CANopenFD" fileName="Services.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <DeviceIdentity>
        <vendorID>0x1234ABCD</vendorID>
        <deviceName>Counter</deviceName>
      </DeviceIdentity>
      <DeviceFunction>
        <capabilities>
          <label lang="en">Counter and status</label>
          <description lang="en">One TPDO carries ten bytes of process data.</description>
        </capabilities>
      </DeviceFunction>
    </ProfileBody>
  </ISO15745Profile>
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Services network</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>Counter</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>CommunicationNetwork</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_CommunicationNetwork_CANopenFD" fileName="Services.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <ApplicationLayers>
        <CANopenFDObjectList>
          <CANopenFDDataObject index="1000" name="Device type" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Logical devices" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Counter" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1001" name="Error register" objectType="7" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Errors" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1005" name="SYNC" objectType="7" dataType="07">
            <CANopenFDDataElement subIndex="00" name="SYNC identifier" dataType="07"
                modification="true" accessUSDO="rw" accessPDO="no" defaultValue="0x80000180"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1012" name="TIME" objectType="7" dataType="07">
            <CANopenFDDataElement subIndex="00" name="TIME identifier" dataType="07"
                modification="true" accessUSDO="rw" accessPDO="no" defaultValue="0x00000000" actualValue="0x80000100"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1014" name="EMCY" objectType="7" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Emergency identifier" dataType="07"
                modification="true" accessUSDO="rw" accessPDO="no" defaultValue="0x87"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1016" name="Consumer heartbeat" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Highest sub-index" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Producer" dataType="07"
                modification="true" accessUSDO="rw" accessPDO="no" defaultValue="0x00010001" actualValue="0x007FFFFF"/>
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
          <CANopenFDDataObject index="1027" name="Connected modules" objectType="8" dataType="06">
            <CANopenFDDataElement subIndex="00" name="Module count" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1030" name="Versions" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Highest sub-index" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Application layer" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x51500110"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1032" name="Active errors" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no"/>
            <CANopenFDDataElement subIndex="01" name="Latest error" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1800" name="TPDO1 communication" objectType="9" dataType="20">
            <CANopenFDDataElement subIndex="00" name="Highest sub-index" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="COB-ID" dataType="07"
                modification="true" accessUSDO="rw" accessPDO="no" actualValue="0x187"/>
            <CANopenFDDataElement subIndex="02" name="Transmission" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="255"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1A00" name="TPDO1 mapping" objectType="9" dataType="21">
            <CANopenFDDataElement subIndex="00" name="Entries" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="Counter mapping" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x20000040"/>
            <CANopenFDDataElement subIndex="02" name="Status mapping" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x20010010"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="2000" name="Counter" objectType="7" dataType="1B">
            <CANopenFDDataElement subIndex="00" name="Ticks" dataType="1B"
                modification="true" accessUSDO="ro" accessPDO="t" accessSRDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="2001" name="Status" objectType="7" dataType="06">
            <CANopenFDDataElement subIndex="00" name="Flags" dataType="06"
                modification="true" accessUSDO="no" accessPDO="t" accessSRDO="no"/>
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
        <CANopenFDGeneralProperties granularity="0" nrOfTxPDO="1"/>
        <deviceCommissioning nodeID="7" nodeName="Counter" actualBitrates="21"
                             networkID="1" networkName="Lab" master="false"/>
      </NetworkManagement>
    </ProfileBody>
  </ISO15745Profile>
</ISO15745ProfileContainer>
