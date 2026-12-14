namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// The JavaScript texts printed in the page head
/// </summary>
/// <remarks>
/// Copies, not originals: the WordPress plugin, the Shopify embed and the
/// dashboard print the same texts (frontend/src/lib/cdn-origin.ts,
/// plugins/wordpress/includes/class-public.php, core-high-traffic
/// cdn/inlineStoredChoice.ts), and the Okito script expects them. Never change
/// one here alone: the unit tests compare them with those files.
/// </remarks>
public static class HeadScripts
{
    /// <summary>
    /// IAB TCF stub: __tcfapi exists, and queues calls, before ad tags run
    /// </summary>
    public const string TCF_STUB = """
          (function(){var w=window;if(typeof w.__tcfapi==="function")return;var q=[];
          w.__tcfapi=function(){var a=arguments;if(!a.length)return q;if(a[0]==="ping"&&typeof a[2]==="function"){a[2]({gdprApplies:undefined,cmpLoaded:false,cmpStatus:"stub",apiVersion:"2.4"},true);}else{q.push(a);}};w.__tcfapi.a=q;
          (function f(){if(w.frames.__tcfapiLocator)return;if(document.body){var i=document.createElement("iframe");i.name="__tcfapiLocator";i.style.display="none";document.body.appendChild(i);}else{setTimeout(f,5);}})();
          w.__okitoTcfApiBridgeBound=true;var k={ping:1,getTCData:1,getInAppTCData:1,getVendorList:1,addEventListener:1,removeEventListener:1};w.addEventListener("message",function(e){if(!e.source||!e.origin||e.origin==="null")return;var s=typeof e.data==="string",p;try{p=s?JSON.parse(e.data):e.data;}catch(x){return;}var c=p&&p.__tcfapiCall;if(!c||typeof w.__tcfapi!=="function")return;var r=function(v,ok){var m={__tcfapiReturn:{returnValue:v,success:ok,callId:c.callId}};try{e.source.postMessage(s?JSON.stringify(m):m,e.origin);}catch(x){}};if(!Object.prototype.hasOwnProperty.call(k,c.command)){r({msg:"Unknown command"},false);return;}w.__tcfapi(c.command,c.version,r,c.parameter);},false);})();
        """;

    /// <summary>
    /// IAB GPP stub: __gpp exists before ad tags run on a US State Laws site
    /// </summary>
    public const string GPP_STUB = """
          (function(){var w=window;if(typeof w.__gpp==="function")return;
          var ping=function(){return {gppVersion:"1.1",cmpStatus:"stub",cmpDisplayStatus:"hidden",signalStatus:"not ready",supportedAPIs:["7:usnat"],cmpId:0,sectionList:[],applicableSections:[],gppString:"",parsedSections:{}}};
          var g=function(){var a=arguments;if(!a.length||(a.length===1&&a[0]==="queue"))return g.queue;if(a.length===1&&a[0]==="events")return g.events;var c=a[0],cb=a[1],p=a[2];
          if(c==="ping"){if(typeof cb==="function")cb(ping(),true);}
          else if(c==="addEventListener"){g.lastId=(g.lastId||0)+1;g.events.push({id:g.lastId,callback:cb,parameter:p});if(typeof cb==="function")cb({eventName:"listenerRegistered",listenerId:g.lastId,data:true,pingData:ping()},true);}
          else if(c==="removeEventListener"){var ok=false;for(var i=0;i<g.events.length;i++){if(g.events[i].id==p){g.events.splice(i,1);ok=true;break;}}if(typeof cb==="function")cb({eventName:"listenerRemoved",listenerId:p,data:ok,pingData:ping()},true);}
          else if(c==="hasSection"){if(typeof cb==="function")cb(false,true);}
          else if(c==="getSection"||c==="getField"){if(typeof cb==="function")cb(null,true);}
          else{g.queue.push([].slice.call(a));}};
          g.queue=[];g.events=[];w.__gpp=g;
          (function f(){if(w.frames.__gppLocator)return;if(document.body){var i=document.createElement("iframe");i.name="__gppLocator";i.style.display="none";document.body.appendChild(i);}else{setTimeout(f,5);}})();
          w.addEventListener("message",function(e){if(!e.source||!e.origin||e.origin==="null")return;var s=typeof e.data==="string",d;try{d=s?JSON.parse(e.data):e.data;}catch(x){return;}var c=d&&d.__gppCall;if(!c||typeof w.__gpp!=="function")return;w.__gpp(c.command,function(r,ok){var m={__gppReturn:{returnValue:r,success:ok,callId:c.callId}};try{e.source.postMessage(s?JSON.stringify(m):m,e.origin);}catch(x){}},"parameter" in c?c.parameter:null);},false);})();
        """;

    /// <summary>
    /// Applies a returning visitor's stored choice before any Google tag runs.
    /// {0} in this text stands for the Website Key.
    /// </summary>
    public const string STORED_CHOICE = """
        (function(){try{var S='{0}',w=window,K=function(k){return String(k||'').replace(/^[a-z]{2}_/,'')},m=JSON.parse(w.localStorage.getItem('okito_gcm_state')||'null');if(!m||m.v!==1||K(m.k)!==K(S)||!(m.x>Date.now())||navigator.globalPrivacyControl===true||!/^cm_(tcf_)?consent_/.test(m.r)||!m.rt)return;var r=JSON.parse(w.localStorage.getItem(m.r)||'null');if(!r||r.timestamp!==m.rt)return;if(m.sh){var c=String(document.cookie||'').split(/; */),n=m.sh+'=';for(var j=0;c.length>j;j++){if(c[j].indexOf(n)===0){var d=JSON.parse(decodeURIComponent(c[j].slice(n.length)));if(d&&d.d&&Date.parse(d.d.timestamp||'')>Date.parse(m.rt))return;}}}var t=['ad_storage','ad_user_data','ad_personalization','analytics_storage','functionality_storage','personalization_storage','security_storage'],o={};for(var i=0;t.length>i;i++){var v=m.s&&m.s[t[i]];if(v!=='granted'&&v!=='denied')return;o[t[i]]=v;}if(o.security_storage!=='granted')return;gtag('consent','update',o);w.__okitoInlineConsent.applied=o;}catch(e){}})();
        """;
}
