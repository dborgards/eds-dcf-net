<?xml version="1.0" encoding="utf-8"?>
<co:ISO15745ProfileContainer xmlns:co="http://www.canopen.org/xml/1.1" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <co:ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification></ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName></ProfileName>
      <ProfileSource></ProfileSource>
      <ProfileClassID>Device</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="co:ProfileBody_Device_CANopen" fileName="sample-node.dcf" fileCreator="EdsDcf Studio" fileCreationDate="2026-12-20" fileCreationTime="10:00:00" fileVersion="1" fileModificationDate="2026-12-20" fileModificationTime="10:00:00" fileModifiedBy="EdsDcf Studio">
      <co:DeviceIdentity>
        <co:vendorName>Example Vendor</co:vendorName>
        <co:vendorID>0x00000001</co:vendorID>
        <co:productName>Sample Valve Controller</co:productName>
        <co:productID>0x00000002</co:productID>
        <co:orderNumber>SVC-100</co:orderNumber>
        <co:version versionType="FW">65538</co:version>
      </co:DeviceIdentity>
      <co:DeviceManager />
      <co:DeviceFunction>
        <co:capabilities>
          <co:characteristicsList>
            <co:characteristic>
              <co:characteristicName>
                <label lang="en">Product name</label>
              </co:characteristicName>
              <co:characteristicContent>
                <label lang="en">Sample Valve Controller</label>
              </co:characteristicContent>
            </co:characteristic>
          </co:characteristicsList>
        </co:capabilities>
      </co:DeviceFunction>
    </ProfileBody>
  </co:ISO15745Profile>
  <co:ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification></ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName></ProfileName>
      <ProfileSource></ProfileSource>
      <ProfileClassID>CommunicationNetwork</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="co:ProfileBody_CommunicationNetwork_CANopen" fileName="sample-node.dcf" fileCreator="EdsDcf Studio" fileCreationDate="2026-12-20" fileCreationTime="10:00:00" fileVersion="1" fileModificationDate="2026-12-20" fileModificationTime="10:00:00" fileModifiedBy="EdsDcf Studio">
      <ApplicationLayers>
        <co:CANopenObjectList mandatoryObjects="3" optionalObjects="3" manufacturerObjects="1">
          <CANopenObject index="1000" name="Device Type" objectType="7" dataType="0007" accessType="ro" defaultValue="0x00000000" PDOmapping="no" />
          <CANopenObject index="1001" name="Error Register" objectType="7" dataType="0005" accessType="ro" PDOmapping="optional" />
          <CANopenObject index="1017" name="Producer Heartbeat Time" objectType="7" dataType="0006" accessType="rw" defaultValue="0" PDOmapping="no" actualValue="500" />
          <CANopenObject index="1018" name="Identity Object" objectType="9" subNumber="3">
            <CANopenSubObject subIndex="00" name="Number of Entries" objectType="7" dataType="0005" accessType="ro" defaultValue="2" PDOmapping="no" />
            <CANopenSubObject subIndex="01" name="Vendor ID" objectType="7" dataType="0007" accessType="ro" defaultValue="0x00000001" PDOmapping="no" />
            <CANopenSubObject subIndex="02" name="Product Code" objectType="7" dataType="0007" accessType="ro" defaultValue="0x00000002" PDOmapping="no" />
          </CANopenObject>
          <CANopenObject index="2000" name="Valve Setpoint" objectType="7" dataType="0003" accessType="rw" defaultValue="0" lowLimit="-1000" highLimit="1000" PDOmapping="optional" />
          <CANopenObject index="6000" name="Status Word" objectType="7" dataType="0006" accessType="ro" PDOmapping="optional" />
          <CANopenObject index="6040" name="Control Word" objectType="7" dataType="0006" accessType="rw" PDOmapping="optional" />
        </co:CANopenObjectList>
        <dummyUsage>
          <dummy entry="Dummy0001=0" />
          <dummy entry="Dummy0002=0" />
          <dummy entry="Dummy0003=0" />
          <dummy entry="Dummy0004=0" />
          <dummy entry="Dummy0005=0" />
          <dummy entry="Dummy0006=0" />
          <dummy entry="Dummy0007=0" />
        </dummyUsage>
      </ApplicationLayers>
      <TransportLayers>
        <PhysicalLayer>
          <baudRate defaultValue="250 Kbps">
            <supportedBaudRate value="125 Kbps" />
            <supportedBaudRate value="250 Kbps" />
            <supportedBaudRate value="500 Kbps" />
            <supportedBaudRate value="1000 Kbps" />
          </baudRate>
        </PhysicalLayer>
      </TransportLayers>
      <NetworkManagement>
        <CANopenGeneralFeatures granularity="8" nrOfRxPDO="0" nrOfTxPDO="0" bootUpSlave="true" layerSettingServiceSlave="false" groupMessaging="false" dynamicChannels="0" />
        <CANopenMasterFeatures bootUpMaster="false" />
        <deviceCommissioning nodeID="5" nodeName="Valve 5" actualBaudRate="250 Kbps" networkNumber="1" networkName="Test Network" CANopenManager="false" />
      </NetworkManagement>
    </ProfileBody>
  </co:ISO15745Profile>
</co:ISO15745ProfileContainer>