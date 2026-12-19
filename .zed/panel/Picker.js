(() => {
  if (window.top !== window || window.__zedPick ||
      !/^(localhost|127\.0\.0\.1|\[::1\]|p[0-9a-f]{12,32}\.example)$/.test(location.hostname)) return;
  let enabled = false;
  const box = document.createElement("div");
  box.style.cssText = "position:fixed;z-index:2147483647;pointer-events:none;display:none;box-sizing:border-box;border:2px solid #55b5ff;background:#3a9cff26";
  const tip = document.createElement("span");
  tip.style.cssText = "position:fixed;overflow:hidden;max-width:90vw;text-overflow:ellipsis;white-space:nowrap;background:#1756a6;color:white;border-radius:4px;padding:4px 7px;font:12px Consolas,monospace";
  box.append(tip);
  const hide = () => box.remove();
  const post = chrome.webview.postMessage.bind(chrome.webview);
  const send = message => post({...message, pickerKey:"__PICKER_KEY__"});
  window.__zedPick = value => { enabled = value; hide(); };
  function selector(el) {
    const parts = [];
    for (let n = el; n; n = n.parentElement) {
      if (n.id && document.querySelectorAll("#"+CSS.escape(n.id)).length === 1) {
        parts.unshift("#"+CSS.escape(n.id));
        break;
      }
      let part = CSS.escape(n.localName);
      if (n.classList.length) part += "."+[...n.classList].slice(0,2).map(s => CSS.escape(s)).join(".");
      if (n.parentElement) {
        const same = [...n.parentElement.children].filter(x => x.localName === n.localName);
        if (same.length > 1) part += ":nth-of-type("+(1+same.indexOf(n))+")";
      }
      parts.unshift(part);
      if (document.querySelectorAll(parts.join(" > ")).length === 1) break;
    }
    return parts.join(" > ");
  }
  addEventListener("pointermove", e => {
    if (!(enabled || e.altKey) || !(e.target instanceof Element)) return hide();
    const r = e.target.getBoundingClientRect();
    if (!box.isConnected) document.documentElement.append(box);
    Object.assign(box.style,{display:"block",left:r.x+"px",top:r.y+"px",width:r.width+"px",height:r.height+"px"});
    tip.textContent = selector(e.target);
    tip.style.left = Math.max(2,Math.min(innerWidth-tip.offsetWidth-4,r.left))+"px";
    tip.style.top = Math.min(innerHeight-28,Math.max(2,r.top > 28 ? r.top-26 : r.top+3))+"px";
  },true);
  for(const name of ["pointerdown","mousedown","pointerup","mouseup","click"]) {
    addEventListener(name,async e=>{
      if (!e.isTrusted || !(enabled || e.altKey) || e.button !== 0 || !(e.target instanceof Element)) return;
      e.preventDefault();
      e.stopImmediatePropagation();
      if(name !== "click") return;
      enabled = false;
      hide();
      const el = e.target;
      const css = selector(el);
      const text = !el.closest("input,textarea,select,[contenteditable]") &&
        el.matches("h1,h2,h3,h4,h5,h6,button,label,a,p,span,li") &&
        !el.querySelector("input,textarea,select,[contenteditable]") ?
        (el.innerText||"").replace(/\s+/g," ").trim().slice(0,80) : "";
      send({selector:css,tag:el.localName,classes:[...el.classList].slice(0,12),id:el.id||null,text});
    },true);
  }
  addEventListener("keydown",e=>{
    if(e.key==="Escape"){window.__zedPick(false);send({cancel:true});}
  },true);
  addEventListener("keyup",e=>{if(!enabled && e.key==="Alt")hide();},true);
  addEventListener("blur",hide);
  addEventListener("scroll",hide,true);
})();
